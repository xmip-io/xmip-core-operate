//! The runtime's side of `xmip_operate.h`: the table a surface calls, and
//! the operator's exports.
//!
//! ADR-0027. `xmip-core-observe` publishes a [`Snapshot`]; this hands it to a
//! surface through the C table in `xmip-core-abi`. Every call reads that
//! snapshot and nothing else — no call here makes execution wait. What the
//! table stands for — its snapshot, what it holds, what is published — is
//! [`crate::operator`]'s, outside this folder.
//!
//! In `ffi/`, the one folder of this crate that may hold unsafe code
//! (ADR-0050, amendment 2026-11-16): a surface hands over `out` and `out_len`
//! and the header promises they are written.
#![expect(
    unsafe_code,
    reason = "each entry reads the operator behind the table's context and the text a surface \
              hands over, and writes where it was told"
)]

use std::ffi::c_void;
use std::time::Duration;

use abi::ffi::{Str, status};
use abi::operate::{HealthEntry, Measurement, Operate};

use crate::ffi::publication::view::record;
use crate::ffi::rule::fill;
use crate::ffi::text::{scope_text, texts};
use crate::operator::{CHANGED, Operator};
use crate::wire::from_wire_counted;

impl Operator {
    /// The C table over this operator. The surface holds the table and calls
    /// `destroy` when it is done; until then `self` must not move.
    #[must_use]
    pub fn table(self: Box<Self>) -> Operate {
        Operate {
            abi_version: abi::operate::XMIP_OPERATE_VERSION,
            ctx: Box::into_raw(self).cast(),
            health: Some(health_entry),
            measure: Some(measure_entry),
            pause: Some(pause_entry),
            resume: Some(resume_entry),
            destroy: Some(destroy_entry),
        }
    }
}

/// The operator a table's `ctx` points at, as [`Operator::table`] boxed it:
/// the header carries it as `void *`.
fn operator_at(ctx: *mut c_void) -> *mut Operator {
    ctx.cast()
}

/// `health` in the table. Fill up to `cap`, report the true count.
///
/// # Safety
/// `ctx` came from [`Operator::table`]; `out` has room for `cap` entries;
/// `out_len` is writable.
unsafe extern "C" fn health_entry(
    ctx: *mut c_void,
    scope: Str<'_>,
    out: *mut HealthEntry<'_>,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        // SAFETY: `ctx` came from `Operator::table` per the contract; what a
        // call lends is valid only until the next call on the table (section
        // 5), so a surface makes one call on it at a time.
        let operator = unsafe { &mut *operator_at(ctx) };
        // SAFETY: `scope` points at its stated length per the contract.
        let Some(text) = (unsafe { scope_text(scope) }) else {
            return status::MALFORMED;
        };

        operator.held_health = operator.snapshot().health(text);
        let held = &operator.held_health;

        // SAFETY: `out` has room for `cap` entries and `out_len` is writable
        // per the contract; each entry borrows what the operator holds,
        // lent until the next call on the table, so `out` is cast to that
        // borrow.
        unsafe { fill(held.iter().map(record), out.cast(), cap, out_len) };

        if held.is_empty() {
            status::NOT_FOUND
        } else {
            status::OK
        }
    })
}

/// `measure` in the table. One entry: the sum over the scope.
///
/// # Safety
/// As for [`health_entry`].
unsafe extern "C" fn measure_entry(
    ctx: *mut c_void,
    scope: Str<'_>,
    what: i32,
    out: *mut Measurement<'_>,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        // SAFETY: `ctx` came from `Operator::table` per the contract; what a
        // call lends is valid only until the next call on the table (section
        // 5), so a surface makes one call on it at a time.
        let operator = unsafe { &mut *operator_at(ctx) };
        // SAFETY: `scope` points at its stated length per the contract.
        let Some(text) = (unsafe { scope_text(scope) }) else {
            return status::MALFORMED;
        };
        let Some(kind) = from_wire_counted(what) else {
            return status::INVALID;
        };

        operator.held_count = operator.snapshot().measure(text, kind);

        let Some(count) = &operator.held_count else {
            // SAFETY: `out_len` is writable per the contract.
            unsafe { *out_len = 0 };

            return status::NOT_FOUND;
        };

        // SAFETY: `out_len` is writable per the contract.
        unsafe { *out_len = 1 };

        if cap == 0 {
            return status::OK;
        }

        let entry = Measurement {
            scope: Str::new(&count.scope),
            counted: what,
            value: count.value,
            window_start_unix_nanos: count.window_start_unix_nanos,
            window_end_unix_nanos: count.window_end_unix_nanos,
            observed_unix_nanos: count.observed_unix_nanos,
        };

        // SAFETY: `cap >= 1`, so `out` has room for one entry; its scope
        // borrows what the operator holds, lent until the next call on the
        // table, so `out` is cast to that borrow.
        unsafe { out.cast::<Measurement<'_>>().write(entry) };

        status::OK
    })
}

/// `pause` in the table. Pause everything at and beneath the scope, by `who`.
///
/// The first operation on this boundary that acts rather than reads. It
/// changes the published snapshot, so the next read — by this table or any
/// other — sees the pause. `XMIP_E_NOT_FOUND` when the scope names nothing.
///
/// # Safety
/// `ctx` came from [`Operator::table`]; `scope` and `who` each point at their
/// stated length of readable bytes.
unsafe extern "C" fn pause_entry(ctx: *mut c_void, scope: Str<'_>, who: Str<'_>) -> i32 {
    abi::guarded(status::PANIC, || {
        // SAFETY: `ctx` came from `Operator::table` per the contract; what a
        // call lends is valid only until the next call on the table (section
        // 5), so a surface makes one call on it at a time.
        let operator = unsafe { &mut *operator_at(ctx) };
        let strings = [scope, who];
        // SAFETY: both point at their stated lengths per the contract.
        let Some([text, who]) = (unsafe { texts(strings) }) else {
            return status::MALFORMED;
        };

        let now = observe::now_unix_nanos();
        let paused = operator
            .source
            .mutate(|snapshot| snapshot.pause(text, who, now));

        if paused == 0 {
            status::NOT_FOUND
        } else {
            CHANGED.raise();
            status::OK
        }
    })
}

/// `resume` in the table. Resume everything at and beneath the scope.
///
/// # Safety
/// As for [`pause_entry`], without `who`.
unsafe extern "C" fn resume_entry(ctx: *mut c_void, scope: Str<'_>) -> i32 {
    abi::guarded(status::PANIC, || {
        // SAFETY: `ctx` came from `Operator::table` per the contract; what a
        // call lends is valid only until the next call on the table (section
        // 5), so a surface makes one call on it at a time.
        let operator = unsafe { &mut *operator_at(ctx) };
        // SAFETY: `scope` points at its stated length per the contract.
        let Some(text) = (unsafe { scope_text(scope) }) else {
            return status::MALFORMED;
        };

        let resumed = operator.source.mutate(|snapshot| snapshot.resume(text));

        if resumed == 0 {
            status::NOT_FOUND
        } else {
            CHANGED.raise();
            status::OK
        }
    })
}

/// `destroy` in the table. After this nothing borrowed from it is valid.
///
/// # Safety
/// `ctx` came from [`Operator::table`] and is not used again.
unsafe extern "C" fn destroy_entry(ctx: *mut c_void) {
    abi::guarded((), || {
        // SAFETY: `ctx` was produced by `Box::into_raw` in `table`, and is
        // freed once.
        drop(unsafe { Box::from_raw(operator_at(ctx)) });
    });
}

/// Wait for the immutable operator snapshot to advance.
///
/// A surface blocks its own background observer here; execution only replaces
/// PUBLISHED and raises the revision. Timeout is a successful
/// unchanged answer, which lets a caller notice cancellation without inventing
/// a change.
///
/// # Safety
/// `out_revision` must be writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_wait_change_v1(
    after_revision: u64,
    timeout_ms: u32,
    out_revision: *mut u64,
) -> i32 {
    abi::guarded(status::PANIC, || {
        if out_revision.is_null() {
            return status::INVALID;
        }

        let revision = CHANGED.wait(after_revision, Duration::from_millis(u64::from(timeout_ms)));

        // SAFETY: checked for null above; the caller promises writable storage.
        unsafe { out_revision.write(revision) };
        status::OK
    })
}

/// The one symbol a surface loads. `XMIP_OPERATE_ENTRYPOINT` in the header.
///
/// Fills `out` and returns `XMIP_OK`, or returns a status and leaves `out`
/// untouched. A version this build does not speak is `XMIP_E_UNSUPPORTED`
/// here rather than a failure on the first call. A runtime that has published
/// nothing yet still answers — with [`crate::operator::unconfigured`], which is the truth about
/// it — rather than with an empty tree a surface would have to guess at.
///
/// # Safety
/// `out` must be writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_operate_v1(version: u32, out: *mut Operate) -> i32 {
    abi::guarded(status::PANIC, || {
        if version != abi::operate::XMIP_OPERATE_VERSION {
            return status::UNSUPPORTED;
        }

        // SAFETY: `out` is writable per the contract.
        unsafe { out.write(Box::new(Operator::live()).table()) };

        status::OK
    })
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::ffi::text::lent as text;
    use crate::operator::publish;
    use abi::operate::{counted, health};
    use observe::{Count, HealthRecord, Snapshot};
    use observe::{Counted, Health};

    /// The node the snapshot is of: the test cluster's first.
    fn node() -> String {
        configure::fixture::test_cluster().node_scope(0)
    }

    fn snapshot() -> Snapshot {
        let mut snapshot = Snapshot::new();

        snapshot.record_health(HealthRecord {
            scope: format!("{}/transport/ftp", node()),
            health: Health::Fine,
            severity: 0,
            evidence: String::new(),
            observed_unix_nanos: 10,
        });
        snapshot.record_health(HealthRecord {
            scope: format!("{}/transport/sftp", node()),
            health: Health::Done,
            severity: 90,
            evidence: "refused by party-x".into(),
            observed_unix_nanos: 11,
        });
        snapshot.record_count(Count {
            scope: format!("{}/transport/ftp", node()),
            counted: Counted::Streams,
            value: 40,
            window_start_unix_nanos: 0,
            window_end_unix_nanos: 60,
            observed_unix_nanos: 60,
        });
        snapshot.record_count(Count {
            scope: format!("{}/transport/sftp", node()),
            counted: Counted::Streams,
            value: 2,
            window_start_unix_nanos: 0,
            window_end_unix_nanos: 60,
            observed_unix_nanos: 60,
        });

        snapshot
    }

    #[test]
    fn a_surface_reads_health_worst_first_through_the_table() {
        let table = Box::new(Operator::new(snapshot())).table();
        let mut out = [HealthEntry {
            scope: Str::empty(),
            health: 0,
            severity: 0,
            evidence: Str::empty(),
            observed_unix_nanos: 0,
        }; 4];
        let mut len = 0usize;

        // SAFETY: the table came from `Operator::table`; `out` has 4 entries.
        let code = unsafe {
            (table.health.expect("the table should carry health"))(
                table.ctx,
                Str::new(&node()),
                out.as_mut_ptr(),
                out.len(),
                &raw mut len,
            )
        };

        assert_eq!(code, status::OK);
        assert_eq!(len, 2);
        assert_eq!(out[0].health, health::DONE);
        assert_eq!(text(out[0].evidence), "refused by party-x");

        // SAFETY: not used after this.
        unsafe { (table.destroy.expect("the table should carry destroy"))(table.ctx) };
    }

    #[test]
    fn a_short_buffer_is_told_the_true_count_and_nothing_is_truncated_silently() {
        let table = Box::new(Operator::new(snapshot())).table();
        let mut len = 0usize;

        // SAFETY: `cap` is 0, so `out` is never written.
        let code = unsafe {
            (table.health.expect("the table should carry health"))(
                table.ctx,
                Str::new(&node()),
                core::ptr::null_mut(),
                0,
                &raw mut len,
            )
        };

        assert_eq!(code, status::OK);
        assert_eq!(len, 2, "the surface asks again with a bigger buffer");

        // SAFETY: not used after this.
        unsafe { (table.destroy.expect("the table should carry destroy"))(table.ctx) };
    }

    #[test]
    fn a_node_measurement_is_the_sum_and_a_scope_with_nothing_is_not_found() {
        let table = Box::new(Operator::new(snapshot())).table();
        let mut out = Measurement {
            scope: Str::empty(),
            counted: 0,
            value: 0,
            window_start_unix_nanos: 0,
            window_end_unix_nanos: 0,
            observed_unix_nanos: 0,
        };
        let mut len = 0usize;

        // SAFETY: per the table's contract; `out` has room for one.
        let code = unsafe {
            (table.measure.expect("the table should carry measure"))(
                table.ctx,
                Str::new(&node()),
                counted::STREAMS,
                &raw mut out,
                1,
                &raw mut len,
            )
        };

        assert_eq!(code, status::OK);
        assert_eq!(out.value, 42);

        let nowhere = format!("xmip:///{}", configure::fixture::test_cluster().other());
        // SAFETY: as above.
        let missing = unsafe {
            (table.measure.expect("the table should carry measure"))(
                table.ctx,
                Str::new(&nowhere),
                counted::STREAMS,
                &raw mut out,
                1,
                &raw mut len,
            )
        };

        assert_eq!(missing, status::NOT_FOUND);
        assert_eq!(len, 0);

        // SAFETY: not used after this.
        unsafe { (table.destroy.expect("the table should carry destroy"))(table.ctx) };
    }

    #[test]
    fn the_exports_have_the_shapes_the_binding_declares() {
        let _: abi::operate::WaitChangeFn = xmip_wait_change_v1;
        let _: abi::operate::OperateFn = xmip_operate_v1;
    }

    #[test]
    fn the_export_refuses_a_version_it_does_not_speak_and_leaves_out_alone() {
        let mut out = std::mem::MaybeUninit::<Operate>::uninit();

        // SAFETY: `out` is writable; on refusal it is not written.
        let code = unsafe { xmip_operate_v1(99, out.as_mut_ptr()) };

        assert_eq!(code, status::UNSUPPORTED);
    }

    #[test]
    fn a_surface_built_before_the_bands_were_renumbered_is_refused() {
        // Version 1 numbered the Topology's bands and columns otherwise; a
        // surface built against it would draw one band as another (the
        // estate code review, 2026-12-06).
        let mut out = std::mem::MaybeUninit::<Operate>::uninit();

        // SAFETY: `out` is writable; on refusal it is not written.
        let code = unsafe { xmip_operate_v1(1, out.as_mut_ptr()) };

        assert_eq!(code, status::UNSUPPORTED);
    }

    #[test]
    fn a_surface_built_before_an_act_could_be_uncertain_is_refused() {
        // Version 2 knew three outcomes; a surface built against it would
        // say an act that may have been done was refused.
        let mut out = std::mem::MaybeUninit::<Operate>::uninit();

        // SAFETY: `out` is writable; on refusal it is not written.
        let code = unsafe { xmip_operate_v1(2, out.as_mut_ptr()) };

        assert_eq!(abi::operate::XMIP_OPERATE_VERSION, 3);
        assert_eq!(code, status::UNSUPPORTED);
    }

    #[test]
    fn a_table_handed_out_before_a_node_started_sees_it_afterwards() {
        let mut out = std::mem::MaybeUninit::<Operate>::uninit();

        // SAFETY: `out` is writable.
        let code = unsafe { xmip_operate_v1(abi::operate::XMIP_OPERATE_VERSION, out.as_mut_ptr()) };
        assert_eq!(code, status::OK);

        // SAFETY: the export wrote a complete table.
        let table = unsafe { out.assume_init() };

        // Published *after* the surface took its table — the order the GUI
        // does it in: load the library, then start the node. The first build
        // copied the snapshot at creation and never saw the node.
        publish(snapshot());

        let mut len = 0usize;

        // SAFETY: `cap` is 0, so nothing is written but `len`.
        let found = unsafe {
            (table.health.expect("the table should carry health"))(
                table.ctx,
                Str::new(&node()),
                core::ptr::null_mut(),
                0,
                &raw mut len,
            )
        };

        assert_eq!(found, status::OK);
        assert_eq!(len, 2);

        // SAFETY: not used after this.
        unsafe { (table.destroy.expect("the table should carry destroy"))(table.ctx) };
    }

    #[test]
    fn a_kind_this_build_does_not_know_is_refused_as_invalid() {
        let table = Box::new(Operator::new(snapshot())).table();
        let mut len = 0usize;

        // SAFETY: `cap` is 0, so `out` is never written.
        let code = unsafe {
            (table.measure.expect("the table should carry measure"))(
                table.ctx,
                Str::new(&node()),
                99,
                core::ptr::null_mut(),
                0,
                &raw mut len,
            )
        };

        assert_eq!(code, status::INVALID);

        // SAFETY: not used after this.
        unsafe { (table.destroy.expect("the table should carry destroy"))(table.ctx) };
    }
}
