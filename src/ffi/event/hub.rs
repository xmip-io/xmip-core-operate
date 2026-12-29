//! `xmip_operate.h` section 11, the process's hub: subscribe, drain, listen,
//! unsubscribe and publish, forwarded to `xmip-core-cluster`'s `Hub::process`
//! (ADR-0065, ADR-0052). The node's side only: a remote build carries none
//! of it (`ffi::event`). No argument names the subscriber: it is the caller
//! this process proves to be (`crossing::subscriber`; ADR-0019, amendment
//! 2026-11-11).
//!
//! A drained batch owns what it hands out: the Events, the text of their
//! identifiers, and the header's structs borrowing from both; one call
//! frees it (section 8's pattern). A listening subscription calls back on
//! the cluster's delivery listener thread with one Event borrowed for the call.
//!
//! In `ffi/`, the one folder of this crate that may hold unsafe code
//! (ADR-0050, amendment 2026-11-16): a program hands over where to write.
#![expect(
    unsafe_code,
    reason = "a subscription and a batch cross as handles the program frees, and each export \
              writes where it was told"
)]

use std::ffi::c_void;
use std::sync::Arc;
use std::time::Duration;

use abi::ffi::{Str, status};
use abi::operate::event::{
    Callback, Event as Wire, EventBatch, EventFilter, EventSubscription as Handle,
};
use xcluster::delivery::hub::{EventSubscription, Hub};
use xcluster::delivery::listener::Listener;
use xevent::Event;

use crate::Refusal;
use crate::ffi::text::{Context, tell, with_held};

use super::crossing::{Texts, asked, event_of, subscriber, texts_of, view_of};

/// What a subscription handle holds: a queue the program drains, or a
/// listener calling it back, which is held only to be dropped.
struct Held {
    drained: Option<EventSubscription>,
    listening: Option<Listener>,
}

/// A drained batch: the Events, their texts, the header's structs
/// borrowing from both, and who was not heard when it was drained. Nothing
/// here moves while the batch lives: each borrow is of a heap buffer the
/// batch owns. The program holds the views until it frees the batch, a life
/// no Rust lifetime names, so they are kept as `'static` and the borrowers
/// are dropped before what they borrow.
pub(super) struct Batch {
    views: Vec<Wire<'static>>,
    _texts: Vec<Texts<'static>>,
    _events: Vec<Arc<Event>>,
    pub(super) unheard: Vec<observe::Unheard>,
    pub(super) unheard_changed: bool,
}

/// `xcluster::delivery::hub::Hub::subscribe` on the process's hub, forwarded, as the
/// subscriber this process proves to be (`crossing::subscriber`): no
/// argument names a Party.
///
/// # Safety
/// Every `Str` points at its stated length of readable bytes; `filter` is
/// null or a readable filter whose lists hold their stated lengths; `out`
/// and `said_len` are writable; `said` has room for `said_cap` bytes.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_event_subscribe_v1(
    program: Str<'_>,
    directory: Str<'_>,
    filter: *const EventFilter<'_>,
    capacity: usize,
    out: *mut *mut Handle,
    said: *mut u8,
    said_cap: usize,
    said_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    abi::guarded(status::PANIC, || unsafe {
        event_subscribe(
            program, directory, filter, capacity, out, said, said_cap, said_len,
        )
    })
}

/// [`xmip_event_subscribe_v1`] within its guard.
#[expect(clippy::too_many_arguments, reason = "the export's own parameters")]
unsafe fn event_subscribe(
    program: Str<'_>,
    directory: Str<'_>,
    filter: *const EventFilter<'_>,
    capacity: usize,
    out: *mut *mut Handle,
    said: *mut u8,
    said_cap: usize,
    said_len: *mut usize,
) -> i32 {
    // SAFETY: out is writable per the contract.
    unsafe { *out = core::ptr::null_mut() };
    // SAFETY: said_len is writable per the contract.
    unsafe { *said_len = 0 };
    // SAFETY: the caller upholds the header's contract on every argument.
    let asked = unsafe { asked(program, directory, filter) };
    let (audit, filter) = match asked {
        Ok(asked) => asked,
        Err(code) => return code,
    };

    let subscribed = subscriber(&filter, &audit).and_then(|subscriber| {
        Hub::process()
            .subscribe(subscriber, filter, capacity)
            .map_err(|refused| Refusal::Auth(refused.to_string()))
    });
    match subscribed {
        Ok(subscription) => {
            // SAFETY: out is writable; the box is the handle's until freed.
            unsafe { *out = handle(Some(subscription), None) };
            status::OK
        }
        // SAFETY: said and said_len per the contract.
        Err(refused) => unsafe { tell(Err(refused), said, said_cap, said_len) },
    }
}

/// `xcluster::delivery::hub::EventSubscription::listen`, forwarded: `callback` with
/// `context` for each Event, on the listener's thread.
///
/// # Safety
/// As [`xmip_event_subscribe_v1`]; `callback` may be called with `context`
/// from another thread until the handle is unsubscribed.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_event_listen_v1(
    program: Str<'_>,
    directory: Str<'_>,
    filter: *const EventFilter<'_>,
    capacity: usize,
    callback: Callback,
    context: *mut c_void,
    out: *mut *mut Handle,
    said: *mut u8,
    said_cap: usize,
    said_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    abi::guarded(status::PANIC, || unsafe {
        event_listen(
            program, directory, filter, capacity, callback, context, out, said, said_cap, said_len,
        )
    })
}

/// [`xmip_event_listen_v1`] within its guard.
#[expect(clippy::too_many_arguments, reason = "the export's own parameters")]
unsafe fn event_listen(
    program: Str<'_>,
    directory: Str<'_>,
    filter: *const EventFilter<'_>,
    capacity: usize,
    callback: Callback,
    context: *mut c_void,
    out: *mut *mut Handle,
    said: *mut u8,
    said_cap: usize,
    said_len: *mut usize,
) -> i32 {
    let mut drained = core::ptr::null_mut();
    // SAFETY: the same contract, passed on whole.
    let code = unsafe {
        xmip_event_subscribe_v1(
            program,
            directory,
            filter,
            capacity,
            &raw mut drained,
            said,
            said_cap,
            said_len,
        )
    };
    // SAFETY: out is writable per the contract.
    unsafe { *out = core::ptr::null_mut() };
    if code != status::OK {
        return code;
    }
    // SAFETY: `drained` is the handle just made, and nobody else has it.
    let held = unsafe { Box::from_raw(drained.cast::<Held>()) };
    let Some(subscription) = held.drained else {
        return status::INTERNAL;
    };
    let context = Context::new(context);

    let listening = subscription.listen(move |event| {
        let texts = texts_of(event);
        let view = view_of(event, &texts);
        // SAFETY: the view and everything it borrows live across the call.
        unsafe { callback(context.get(), &raw const view) };
    });
    match listening {
        Ok(listener) => {
            // SAFETY: out is writable; the box is the handle's until freed.
            unsafe { *out = handle(None, Some(listener)) };
            status::OK
        }
        Err(unstarted) => {
            let refusal = Refusal::Capacity(unstarted.to_string());
            // SAFETY: said and said_len per the contract.
            unsafe { tell(Err(refusal), said, said_cap, said_len) }
        }
    }
}

/// `xcluster::delivery::hub::EventSubscription::next`, forwarded, as a batch.
///
/// # Safety
/// `subscription` is a handle subscribe returned and nobody unsubscribed;
/// every `out_` pointer is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_event_next_v1(
    subscription: *mut Handle,
    timeout_ms: u32,
    max: usize,
    out_batch: *mut *mut EventBatch,
    out_events: *mut *const Wire<'_>,
    out_len: *mut usize,
    out_refused: *mut u64,
) -> i32 {
    let drained = |held: &Held| {
        // SAFETY: the caller's contract is this export's, passed on whole.
        unsafe {
            event_next(
                held,
                (timeout_ms, max),
                out_batch,
                out_events,
                out_len,
                out_refused,
            )
        }
    };
    abi::guarded(status::PANIC, || {
        // SAFETY: `out_batch` is writable per the contract.
        unsafe { *out_batch = core::ptr::null_mut() };
        // SAFETY: `out_events` is writable per the contract.
        unsafe { *out_events = core::ptr::null() };
        // SAFETY: `out_len` is writable per the contract.
        unsafe { *out_len = 0 };
        // SAFETY: `out_refused` is writable per the contract.
        unsafe { *out_refused = 0 };
        // SAFETY: per the contract, a live handle or null.
        unsafe { with_held(subscription.cast_const(), status::INVALID, drained) }
    })
}

/// [`xmip_event_next_v1`] over the subscription held, within its guard.
///
/// # Safety
/// Every `out_` pointer is writable.
unsafe fn event_next(
    held: &Held,
    (timeout_ms, max): (u32, usize),
    out_batch: *mut *mut EventBatch,
    out_events: *mut *const Wire<'_>,
    out_len: *mut usize,
    out_refused: *mut u64,
) -> i32 {
    let Some(subscription) = &held.drained else {
        return status::STATE;
    };

    let delivery = subscription.next(Duration::from_millis(u64::from(timeout_ms)), max);
    if delivery.events.is_empty() && delivery.refused == 0 && !delivery.unheard_changed {
        return status::TIMEOUT;
    }
    let texts: Vec<Texts<'_>> = delivery
        .events
        .iter()
        .map(|event| texts_of(event))
        .collect();
    let views: Vec<Wire<'_>> = delivery
        .events
        .iter()
        .zip(&texts)
        .map(|(event, texts)| view_of(event, texts))
        .collect();
    // SAFETY: the views borrow the texts' and the Events' heap buffers,
    // which the batch owns and never moves or changes until it is freed,
    // and the program reads them no longer (section 11): only the lifetime
    // changes, never the layout.
    let views = unsafe { core::mem::transmute::<Vec<Wire<'_>>, Vec<Wire<'static>>>(views) };
    // SAFETY: as for the views: the texts borrow the Events' diagnostics,
    // which live in the batch's own `Arc`s.
    let texts = unsafe { core::mem::transmute::<Vec<Texts<'_>>, Vec<Texts<'static>>>(texts) };
    let batch = Box::new(Batch {
        views,
        _texts: texts,
        _events: delivery.events,
        unheard: delivery.unheard,
        unheard_changed: delivery.unheard_changed,
    });

    // SAFETY: `out_events` is writable; the views live in the batch, whose
    // box is the program's until it frees it.
    unsafe { *out_events = batch.views.as_ptr() };
    // SAFETY: `out_len` is writable per the contract.
    unsafe { *out_len = batch.views.len() };
    // SAFETY: `out_refused` is writable per the contract.
    unsafe { *out_refused = delivery.refused };
    // SAFETY: `out_batch` is writable per the contract.
    unsafe { *out_batch = Box::into_raw(batch).cast::<EventBatch>() };
    status::OK
}

/// Release a batch and everything borrowed from it.
///
/// # Safety
/// `batch` is null or a batch next returned and nobody freed.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_event_batch_free_v1(batch: *mut EventBatch) {
    abi::guarded((), || {
        if !batch.is_null() {
            // SAFETY: per the contract, the box next made, freed once.
            drop(unsafe { Box::from_raw(batch.cast::<Batch>()) });
        }
    });
}

/// Unsubscribe either kind of handle, and return once the subscription's
/// audit records are kept, as the header promises: dropping it in Rust
/// hands them to audit's keeper and never waits (ADR-0065, amendment
/// 2026-09-27), and a program across the boundary that unsubscribes and
/// exits loses none.
///
/// # Safety
/// `subscription` is null or a handle subscribe or listen returned and
/// nobody unsubscribed; nothing borrowed from it is used afterwards.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_event_unsubscribe_v1(subscription: *mut Handle) {
    abi::guarded((), || {
        if !subscription.is_null() {
            // SAFETY: per the contract, the box subscribe or listen made,
            // freed once.
            let held = unsafe { Box::from_raw(subscription.cast::<Held>()) };
            // No callback after this returns, as the header promises.
            if let Some(listener) = held.listening {
                listener.stop();
            }
            drop(held.drained);
            xaudit::keeper::settle();
        }
    });
}

/// `xcluster::delivery::hub::Hub::publish` on the process's hub, forwarded.
///
/// # Safety
/// `event` points at a readable Event whose strings and diagnostics hold
/// their stated lengths; `out_delivered` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_event_publish_v1(
    event: *const Wire<'_>,
    out_delivered: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        // SAFETY: out_delivered is writable per the contract.
        unsafe { *out_delivered = 0 };
        // SAFETY: per the contract, a readable Event or null.
        let Some(wire) = (unsafe { event.as_ref() }) else {
            return status::INVALID;
        };
        // SAFETY: per the contract on its strings.
        match unsafe { event_of(wire) } {
            Ok(event) => {
                let delivered = Hub::process().publish(event);
                // SAFETY: writable per the contract.
                unsafe { *out_delivered = delivered };
                status::OK
            }
            Err(code) => code,
        }
    })
}

/// A new handle's box.
fn handle(drained: Option<EventSubscription>, listening: Option<Listener>) -> *mut Handle {
    let held = Held { drained, listening };
    Box::into_raw(Box::new(held)).cast::<Handle>()
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::ffi::text::lent as read;
    use crate::ffi::text::{items, scope_text};
    use abi::operate::event::{action, outcome};
    use std::path::PathBuf;
    use std::sync::Mutex;
    use std::sync::atomic::{AtomicPtr, Ordering};
    use std::sync::mpsc::{self, Sender};

    #[test]
    fn the_exports_have_the_shapes_the_binding_declares() {
        let _: abi::operate::event::SubscribeFn = xmip_event_subscribe_v1;
        let _: abi::operate::event::ListenFn = xmip_event_listen_v1;
        let _: abi::operate::event::NextFn = xmip_event_next_v1;
        let _: abi::operate::event::BatchFreeFn = xmip_event_batch_free_v1;
        let _: abi::operate::event::UnsubscribeFn = xmip_event_unsubscribe_v1;
        let _: abi::operate::event::PublishFn = xmip_event_publish_v1;
        let _: abi::operate::event::AuthorizeFn = super::super::gate::xmip_event_authorize_v1;
        let _: abi::operate::event::BatchUnheardFn =
            super::super::unheard::xmip_event_batch_unheard_v1;
        let _: abi::operate::event::UnheardFn = super::super::unheard::xmip_event_unheard_v1;
    }

    /// A cluster's scope kept apart for one test, so no other test's Events
    /// reach its subscriber, and the test cluster's first node's name.
    fn apart(test: &str) -> (String, String) {
        let cluster = configure::fixture::test_cluster();
        let scope = format!("{}-ffi-{test}", cluster.scope());
        (scope, cluster.node(0).name.clone())
    }

    /// A temporary audit directory of this test's own, removed once audit's
    /// keeper kept what its subscriptions handed it, and where it is as the
    /// boundary is handed it.
    fn directory(name: &str) -> (audit_file::temporary::Folder, String) {
        let folder = audit_file::temporary::Folder::new(&format!("operate-event-{name}"));
        let at = folder.to_string_lossy().into_owned();
        (folder, at)
    }

    fn subscribe(directory: &str, filter: &EventFilter<'_>) -> *mut Handle {
        // Being in this process admits nobody: the node serving here lends
        // the Party the tests' account is, and the test hands its policy.
        super::super::gate::allowed::policy();
        let mut out = core::ptr::null_mut();
        let mut said = [0u8; 256];
        let mut said_len = 0;
        // SAFETY: every pointer is to a live local of the stated size.
        let code = unsafe {
            xmip_event_subscribe_v1(
                Str::new("xmip-core-runtime tests"),
                Str::new(directory),
                filter,
                0,
                &raw mut out,
                said.as_mut_ptr(),
                said.len(),
                &raw mut said_len,
            )
        };
        let said = String::from_utf8_lossy(&said[..said_len.min(said.len())]);
        assert_eq!(code, status::OK, "{said}");
        out
    }

    #[test]
    fn a_program_subscribing_names_no_party_of_its_own() {
        // The owner, 2026-11-10: a Party is never resolved from what is
        // said, only from what the sender proved. Nothing the program hands
        // over names a Party: the subscriber is the account this process
        // runs as, proven by the operating system's word and resolved
        // through the Parties of the node serving here.
        let (_audit, at) = directory("proven");
        let (cluster, _) = apart("proven");
        let filter = EventFilter {
            types: core::ptr::null(),
            types_len: 0,
            outcomes: core::ptr::null(),
            outcomes_len: 0,
            scope: Str::new(&cluster),
            party: Str::empty(),
        };
        let handle = subscribe(&at, &filter);
        // SAFETY: the handle subscribe just made, live until unsubscribed.
        let held = unsafe { &*handle.cast::<Held>() };
        let subscriber = held
            .drained
            .as_ref()
            .expect("a subscription should be drained")
            .subscriber();
        let allowed = super::super::gate::allowed::PARTY;
        assert_eq!(subscriber.party().to_string(), allowed);
        assert_eq!(subscriber.name(), super::super::gate::allowed::NAME);
        // SAFETY: the handle is unsubscribed once.
        unsafe { xmip_event_unsubscribe_v1(handle) };

        // An account no Party of a node serving here holds subscribes as
        // nobody: refused, in the sentence the export hands back.
        let audit = xaudit::program_audit::ProgramAudit::new(
            "xmip-core-runtime tests",
            Some(audit_file::FileSink::new(&at)),
        );
        let account = r"CORP\nobody-holds-this";
        let asked = xevent::filter::Filter::everything().beneath(&cluster);
        for parties in [
            runtime::parties::Parties::serving(),
            runtime::parties::Parties::default(),
        ] {
            let refused = runtime::plane::caller::subscriber_as(account, &parties, &asked, &audit)
                .expect_err("an account no Party holds should be refused");
            assert!(
                refused.starts_with(&format!("REFUSED: {account}, the account")),
                "{refused}"
            );
            assert!(refused.contains("never one it names"), "{refused}");
        }
        // Audited as the hub audits its own refusals: who asked, as the gate
        // answered, and what for.
        xaudit::keeper::settle();
        let kept =
            std::fs::read_to_string(std::path::Path::new(&at).join(xaudit::audit_store::FILE_NAME))
                .expect("the refusal should be audited");
        for said in ["event.subscribe", "peer-credentials", "nobody-holds-this"] {
            assert!(kept.contains(said), "{said} in {kept}");
        }
    }

    fn raised<'a>(scope: &'a str, diagnostics: &'a [Str<'a>]) -> Wire<'a> {
        Wire {
            id: Str::empty(),
            kind: Str::new("se.xmip.receive.failure"),
            time_unix_nanos: 0,
            action: action::RECEIVE,
            outcome: outcome::FAILURE,
            scope: Str::new(scope),
            journey: Str::new("0198a3c4-0000-7000-8000-000000000001"),
            message: Str::empty(),
            stream: Str::empty(),
            endpoint: Str::new("tcp://0.0.0.0:5000"),
            module: Str::empty(),
            artifact: Str::new("orders"),
            party: Str::empty(),
            diagnostics: diagnostics.as_ptr(),
            diagnostics_len: diagnostics.len(),
        }
    }

    fn publish(event: &Wire<'_>) -> (i32, usize) {
        let mut delivered = 0;
        // SAFETY: the Event and its strings are live locals.
        let code = unsafe { xmip_event_publish_v1(event, &raw mut delivered) };
        (code, delivered)
    }

    /// Drain once: the status, the batch, and where its Events are and how
    /// many, lent until the batch is freed.
    fn next(
        handle: *mut Handle,
        timeout_ms: u32,
    ) -> (i32, *mut EventBatch, *const Wire<'static>, usize) {
        let (mut batch, mut events, mut len, mut refused) =
            (core::ptr::null_mut(), core::ptr::null(), 0, 0);
        // SAFETY: the handle is live and every out pointer is a local.
        let code = unsafe {
            xmip_event_next_v1(
                handle,
                timeout_ms,
                16,
                &raw mut batch,
                &raw mut events,
                &raw mut len,
                &raw mut refused,
            )
        };
        (code, batch, events, len)
    }

    #[test]
    fn a_subscriber_drains_what_it_matches_and_frees_it() {
        let (_audit, at) = directory("drain");
        let (cluster, node) = apart("drain");
        let scope = format!("{cluster}/node/{node}/ReceiveLocation/orders");
        let scope = scope.as_str();
        let failures = [outcome::FAILURE];
        let filter = EventFilter {
            types: core::ptr::null(),
            types_len: 0,
            outcomes: failures.as_ptr(),
            outcomes_len: 1,
            scope: Str::new(&cluster),
            party: Str::empty(),
        };
        let handle = subscribe(&at, &filter);
        let diagnostics = [Str::new("status"), Str::new("refused")];

        assert_eq!(publish(&raised(scope, &diagnostics)), (status::OK, 1));

        let (code, batch, drained, len) = next(handle, 1000);
        // SAFETY: the Events borrow from the batch, freed below after their
        // last read.
        let events = unsafe { items(&drained, len) };
        assert_eq!((code, events.len()), (status::OK, 1));
        let event = &events[0];
        assert_eq!(read(event.kind), "se.xmip.receive.failure");
        assert_eq!(read(event.scope), scope);
        assert_eq!(read(event.artifact), "orders");
        assert_eq!(read(event.journey), "0198a3c4-0000-7000-8000-000000000001");
        assert_eq!(read(event.id).len(), 36, "minted");
        // SAFETY: two strings borrowed from the batch.
        let said = unsafe { items(&event.diagnostics, event.diagnostics_len) };
        assert_eq!(read(said[1]), "refused");
        // SAFETY: the batch is freed once, and nothing of it is read again.
        unsafe { xmip_event_batch_free_v1(batch) };

        let (code, batch, _, _) = next(handle, 1);
        assert_eq!(code, status::TIMEOUT);
        assert!(batch.is_null());
        // SAFETY: the handle is unsubscribed once.
        unsafe { xmip_event_unsubscribe_v1(handle) };

        // Unsubscribing returned once every record of the subscription was
        // kept, and the file is closed: it is read and deleted at once.
        let file = std::path::Path::new(&at).join(xaudit::audit_store::FILE_NAME);
        let audit = std::fs::read_to_string(&file).expect("the audit should be kept");
        assert!(audit.contains("action = \"event.deliver\""), "{audit}");
        assert!(audit.contains("action = \"event.unsubscribe\""), "{audit}");
        std::fs::remove_file(&file).expect("nothing should hold the audit open");
    }

    extern "C" fn told(context: *mut c_void, event: *const Wire<'_>) {
        // SAFETY: the context is the test's sender and the Event lives for
        // the call.
        let tell = unsafe { &*context.cast::<Mutex<Sender<String>>>() };
        // SAFETY: as above.
        let event = unsafe { &*event };
        // SAFETY: an Event's kind points at its stated length of bytes for
        // the call.
        let kind = unsafe { scope_text(event.kind) }
            .expect("an Event's kind should be UTF-8")
            .to_string();
        // A test that stopped listening has failed already.
        drop(
            tell.lock()
                .expect("the test's sender should not be poisoned")
                .send(kind),
        );
    }

    #[test]
    fn a_listener_is_called_back_with_each_event() {
        super::super::gate::allowed::policy();
        let (_audit, at) = directory("listen");
        let (cluster, node) = apart("listen");
        let (tell, heard) = mpsc::channel();
        let tell = Box::new(Mutex::new(tell));
        let filter = EventFilter {
            types: core::ptr::null(),
            types_len: 0,
            outcomes: core::ptr::null(),
            outcomes_len: 0,
            scope: Str::new(&cluster),
            party: Str::empty(),
        };
        let (mut out, mut said, mut said_len) = (core::ptr::null_mut(), [0u8; 64], 0);
        let context: *const Mutex<Sender<String>> = &raw const *tell;
        // SAFETY: the context outlives the handle, which is unsubscribed
        // before it is dropped.
        let code = unsafe {
            xmip_event_listen_v1(
                Str::new("xmip-core-runtime tests"),
                Str::new(&at),
                &raw const filter,
                0,
                told,
                context.cast_mut().cast(),
                &raw mut out,
                said.as_mut_ptr(),
                said.len(),
                &raw mut said_len,
            )
        };
        assert_eq!(code, status::OK);

        publish(&raised(&format!("{cluster}/node/{node}"), &[]));

        let kind = heard
            .recv_timeout(Duration::from_secs(2))
            .expect("the listener should be called back");
        assert_eq!(kind, "se.xmip.receive.failure");
        // SAFETY: the handle is live and unsubscribed once.
        unsafe { xmip_event_unsubscribe_v1(out) };
        drop(tell);
    }

    /// What a callback unsubscribing its own handle is handed: the handle,
    /// once listen gave it; the audit file it reads the moment unsubscribe
    /// returns; and where it says what it read.
    struct Itself {
        handle: AtomicPtr<Handle>,
        file: PathBuf,
        tell: Mutex<Sender<String>>,
    }

    extern "C" fn unsubscribing(context: *mut c_void, _event: *const Wire<'_>) {
        // SAFETY: the context is the test's `Itself`, leaked so that it
        // outlives the listener's thread; the handle is taken once, so it is
        // unsubscribed once.
        let itself = unsafe { &*context.cast::<Itself>() };
        let handle = itself.handle.swap(core::ptr::null_mut(), Ordering::AcqRel);
        if !handle.is_null() {
            // SAFETY: as above.
            unsafe { xmip_event_unsubscribe_v1(handle) };
            let kept = std::fs::read_to_string(&itself.file).unwrap_or_default();
            // A test that stopped listening has failed already.
            drop(
                itself
                    .tell
                    .lock()
                    .expect("the test's sender should not be poisoned")
                    .send(kept),
            );
        }
    }

    #[test]
    fn a_listener_unsubscribed_in_its_own_callback_returns_with_its_records_kept() {
        // The header: unsubscribe called from inside the callback returns
        // without waiting for it, and once the subscription's audit records
        // are kept (ADR-0065, amendment 2026-11-20).
        super::super::gate::allowed::policy();
        let (_audit, at) = directory("listen-itself");
        let (cluster, node) = apart("listen-itself");
        let (tell, heard) = mpsc::channel();
        let itself: &'static Itself = Box::leak(Box::new(Itself {
            handle: AtomicPtr::new(core::ptr::null_mut()),
            file: std::path::Path::new(&at).join(xaudit::audit_store::FILE_NAME),
            tell: Mutex::new(tell),
        }));
        let filter = EventFilter {
            types: core::ptr::null(),
            types_len: 0,
            outcomes: core::ptr::null(),
            outcomes_len: 0,
            scope: Str::new(&cluster),
            party: Str::empty(),
        };
        let (mut out, mut said, mut said_len) = (core::ptr::null_mut(), [0u8; 64], 0);
        let context: *const Itself = itself;
        // SAFETY: every pointer is to a live local of the stated size, and
        // the context lives as long as the process.
        let code = unsafe {
            xmip_event_listen_v1(
                Str::new("xmip-core-runtime tests"),
                Str::new(&at),
                &raw const filter,
                0,
                unsubscribing,
                context.cast_mut().cast(),
                &raw mut out,
                said.as_mut_ptr(),
                said.len(),
                &raw mut said_len,
            )
        };
        assert_eq!(code, status::OK);
        itself.handle.store(out, Ordering::Release);

        publish(&raised(&format!("{cluster}/node/{node}"), &[]));

        let kept = heard
            .recv_timeout(Duration::from_secs(5))
            .expect("the listener should be called back");
        let actions: Vec<&str> = kept
            .lines()
            .filter_map(|line| line.strip_prefix("action = "))
            .collect();
        assert!(
            actions.contains(&"\"event.unsubscribe\""),
            "unsubscribe returned with the close record kept; kept: {actions:?}"
        );
    }

    #[test]
    fn what_the_header_refuses_is_refused() {
        assert_eq!(publish(&raised("", &[])).0, status::INVALID, "a scope");
        let scope = configure::fixture::test_cluster().scope();
        let mut unknown = raised(&scope, &[]);
        unknown.outcome = 8;
        assert_eq!(publish(&unknown).0, status::INVALID);
        let mut malformed = raised(&scope, &[]);
        malformed.journey = Str::new("not a uuid");
        assert_eq!(publish(&malformed).0, status::MALFORMED);
    }
}
