//! `xmip_operate.h` section 28.2: a surface, `operate::surface`'s snapshot
//! and listener, chosen by `operate::surface::choice`, opened, read,
//! followed and asked to act, for every surface in another language — the
//! one the command line reads in Rust. Each export reads what a surface
//! handed over, calls the surface and writes the answer; none decides.
//!
//! In `ffi/`, the one folder of this crate that may hold unsafe code
//! (ADR-0050, amendment 2026-11-16).
#![expect(
    unsafe_code,
    reason = "a surface crosses as a handle the caller frees, and is read back from it"
)]

mod asked;
mod audit;
mod chosen;
mod debugger;
mod opened;
mod read;

use std::sync::atomic::{AtomicBool, AtomicU64, Ordering};
use std::sync::{Arc, Mutex};
use std::time::Duration;

use abi::ffi::status;
use abi::operate::surface::Surface as Handle;
use xcore::lock::Locked;
use xcore::wake::Revision;

pub use asked::{
    xmip_surface_act_v1, xmip_surface_control_v1, xmip_surface_failed_v1, xmip_surface_secrets_v1,
    xmip_surface_set_secret_v1, xmip_surface_standing_v1,
};
pub use audit::xmip_surface_audit_v1;
pub use chosen::{
    xmip_surface_decided_v1, xmip_surface_local_refusal_v1, xmip_surface_named_v1,
    xmip_surface_not_acted_v1, xmip_surface_port_at_v1, xmip_surface_remote_refusal_v1,
    xmip_surface_unlisted_v1, xmip_surface_unnamed_v1,
};
pub use debugger::{
    xmip_surface_debugger_v1, xmip_surface_paused_journey_v1, xmip_surface_set_breakpoint_v1,
};
pub use opened::{
    xmip_surface_answers_v1, xmip_surface_local_v1, xmip_surface_remote_kept_v1,
    xmip_surface_remote_v1, xmip_surface_snapshot_v1, xmip_surface_source_v1,
};
pub use read::{xmip_surface_published_v1, xmip_surface_read_v1};

use crate::ffi::text::with_held;
use crate::surface::SurfaceChange;
use crate::surface::choice::Chosen;
use crate::surface::publication_reading::PublicationReading;

/// What a follow has told: how many times, raised once each telling and
/// waited past by every caller, and the revision it last told, stored
/// before the raise.
#[derive(Default)]
struct Told {
    times: Revision,
    revision: AtomicU64,
    /// Whether a wait is to end with nothing told: taken by the one it ends.
    woken: AtomicBool,
}

/// A surface handed across, and the one follow of it, started the first
/// time a caller waits and ended when the surface is freed.
pub(crate) struct Held {
    surface: Arc<Chosen>,
    told: Arc<Told>,
    /// The follow's end: raised once, waking the follow's wait at once.
    stop: Arc<Revision>,
    following: Mutex<Option<std::thread::JoinHandle<()>>>,
    /// The reading last handed across, and which it was.
    handed: Mutex<(Option<Arc<PublicationReading>>, u64)>,
}

impl Held {
    fn over(surface: Chosen) -> Self {
        Self {
            surface: Arc::new(surface),
            told: Arc::default(),
            stop: Arc::default(),
            following: Mutex::new(None),
            handed: Mutex::new((None, 0)),
        }
    }

    // The surface's own follow (`OperatorSurface::watch`) on a thread of its
    // own, each telling counted: the one follow every waiter shares. Why
    // not, where the thread could not be started.
    fn follow(&self) -> std::io::Result<()> {
        let mut following = self.following.locked();
        if following.is_some() {
            return Ok(());
        }

        let (surface, told, stop) = (
            Arc::clone(&self.surface),
            Arc::clone(&self.told),
            Arc::clone(&self.stop),
        );
        let started = std::thread::Builder::new()
            .name("xmip-surface-follow".to_string())
            .spawn(move || {
                surface
                    .surface()
                    .watch(&stop, &mut |change: &SurfaceChange| {
                        told.revision.store(change.revision, Ordering::Release);
                        told.times.raise();
                    });
            })?;
        *following = Some(started);
        drop(following);
        Ok(())
    }

    // Once told more than `seen` times, once `wake` ends it, or once
    // `within` passed: how many times and the revision last told; why not,
    // where the follow could not be started.
    fn wait(&self, seen: u64, within: Duration) -> std::io::Result<(u64, u64)> {
        self.follow()?;
        let woken = || self.told.woken.swap(false, Ordering::AcqRel);
        let times = self.told.times.wait_unless(seen, within, woken);

        Ok((times, self.told.revision.load(Ordering::Acquire)))
    }

    /// End one wait with nothing told: the one under way, or the next where
    /// none is, so a wake that comes as a wait begins is not missed.
    fn wake(&self) {
        self.told.woken.store(true, Ordering::Release);
        self.told.times.wake();
    }

    /// The follow told to end, its wait woken at once, a node's follow too.
    /// It neither blocks nor fails, so dropping a surface does this and no
    /// more.
    fn tell_end(&self) {
        self.stop.raise();
        if let Chosen::Listener(node) = &*self.surface {
            node.end();
        }
    }

    /// The follow ended and waited for, its lock let go first, so nothing
    /// the surface lent — a keeper's callback — is called after this
    /// returns; the follow's panic, where it panicked.
    fn end(&self) -> std::thread::Result<()> {
        self.tell_end();
        let follow = self.following.locked().take();
        follow.map_or(Ok(()), std::thread::JoinHandle::join)
    }
}

impl Drop for Held {
    fn drop(&mut self) {
        // Told only: the release that frees a surface waits for its follow
        // (`end`).
        self.tell_end();
    }
}

/// `surface` handed across as a handle the caller frees.
pub(crate) fn hand(surface: Chosen) -> *mut Handle {
    Box::into_raw(Box::new(Held::over(surface))).cast::<Handle>()
}

/// Release a surface and end its follow, waiting for it: nothing the
/// surface lent is called after this returns.
///
/// # Safety
/// `surface` is null or a handle this section handed out and nobody freed;
/// nothing borrowed from it is used afterwards.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_surface_free_v1(surface: *mut Handle) {
    abi::guarded((), || {
        if !surface.is_null() {
            // SAFETY: per the contract above, the box this handle was made
            // from, freed once.
            let held = unsafe { Box::from_raw(surface.cast::<Held>()) };
            #[expect(
                clippy::let_underscore_must_use,
                reason = "a follow that panicked has told its last, and the release answers \
                          nothing: its panic is dropped inside this guard"
            )]
            let _ = held.end();
            drop(held);
        }
    });
}

/// Wait until the surface's follow has told more than `seen` times, a wake
/// ends the wait, or `within` milliseconds passed; how many times it told
/// and the revision it last told. The first wait starts the follow, which
/// tells once at once:
/// `XMIP_E_CAPACITY` where its thread could not be started.
///
/// # Safety
/// `surface` is a live handle; `out_told` and `out_revision` are writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_surface_wait_v1(
    surface: *const Handle,
    seen: u64,
    within: u32,
    out_told: *mut u64,
    out_revision: *mut u64,
) -> i32 {
    let waited = |held: &Held| {
        let Ok((told, revision)) = held.wait(seen, Duration::from_millis(u64::from(within))) else {
            // The export has no room for words: the status says a thread
            // could not be started, as section 11's listen does.
            return status::CAPACITY;
        };
        // SAFETY: `out_told` is writable per the contract above.
        unsafe { *out_told = told };
        // SAFETY: `out_revision` is writable per the contract above.
        unsafe { *out_revision = revision };
        status::OK
    };
    // SAFETY: `surface` is a live handle per the contract above.
    abi::guarded(status::PANIC, || unsafe {
        with_held(surface, status::INVALID, waited)
    })
}

/// End one wait on the surface's follow with nothing told, from any thread:
/// the one under way, or the next where none is.
///
/// # Safety
/// `surface` is a live handle.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_surface_wake_v1(surface: *const Handle) -> i32 {
    let woken = |held: &Held| {
        held.wake();
        status::OK
    };
    // SAFETY: `surface` is a live handle per the contract above.
    abi::guarded(status::PANIC, || unsafe {
        with_held(surface, status::INVALID, woken)
    })
}

#[cfg(test)]
mod tests;
