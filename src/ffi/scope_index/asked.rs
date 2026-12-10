//! What a scope tree answers besides a scope: a list of scopes or names, a
//! scope's label, the worst record on a stage, one figure as a measurement,
//! every node's declaration, and what a pattern selects (section 28.1).
#![expect(
    unsafe_code,
    reason = "each export reads the scope tree's handle and what a surface hands over, and \
              writes its answer where it was told"
)]

use abi::ffi::{Str, status};
use abi::operate::Measurement;
use abi::operate::scope_index::{ScopeIndex as Handle, list};
use serde_json::{Value, json};

use super::with_index;
use crate::Refusal;
use crate::ffi::rule::{fill, refuse};
use crate::ffi::text::{scope_text, tell, texts};
use crate::surface::scope_index::ScopeIndex;
use crate::surface::scope_selection::ScopeSelection;
use crate::wire::{from_wire_counted, wire_counted};

/// A list of the index's scopes or names, borrowed, in the fill shape:
/// where a stage begins, the names beneath the root, what a pattern
/// matches, or every scope of the kind a stage configures.
///
/// # Safety
/// `index` is a live handle; `argument` points at its stated length; `out`
/// has room for `cap` entries; `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_scope_index_list_v1(
    index: *const Handle,
    which: u32,
    argument: Str<'_>,
    out: *mut Str<'_>,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    let told = |tree: &ScopeIndex| {
        if out_len.is_null() {
            return status::INVALID;
        }
        // SAFETY: `argument` points at its stated length per the contract
        // above.
        let Some(argument) = (unsafe { scope_text(argument) }) else {
            return status::MALFORMED;
        };
        let listed = match which {
            list::STAGE_SCOPES => tree.stage_scopes_borrowed(argument),
            list::NODES => tree.nodes_borrowed(),
            list::MATCHING => tree.matching_borrowed(argument),
            list::CONFIGURED => tree.configured_borrowed(argument),
            _ => return status::INVALID,
        };
        // SAFETY: `out` has room for `cap` entries; `out_len` is writable;
        // each borrows the handle's index, lent until the handle is freed,
        // so `out` is cast to that borrow.
        unsafe { fill(listed.into_iter().map(Str::new), out.cast(), cap, out_len) };
        status::OK
    };
    // SAFETY: `index` is a live handle per the contract above.
    abi::guarded(status::PANIC, || unsafe { with_index(index, told) })
}

/// What a person reads a scope as, borrowed from the index, static, or from
/// `scope` itself.
///
/// # Safety
/// `index` is a live handle; `scope` points at its stated length; `out` is
/// writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_scope_index_label_v1(
    index: *const Handle,
    scope: Str<'_>,
    out: *mut Str<'_>,
) -> i32 {
    let told = |tree: &ScopeIndex| {
        if out.is_null() {
            return status::INVALID;
        }
        // SAFETY: `scope` points at its stated length per the contract
        // above.
        let Some(scope) = (unsafe { scope_text(scope) }) else {
            return status::MALFORMED;
        };
        // SAFETY: `out` is writable per the contract above; the label
        // borrows the handle's index or the caller's `scope`, each lent
        // longer than the call, so `out` is cast to that borrow.
        unsafe {
            out.cast::<Str<'_>>()
                .write(Str::new(tree.label_borrowed(scope)));
        }
        status::OK
    };
    // SAFETY: `index` is a live handle per the contract above.
    abi::guarded(status::PANIC, || unsafe { with_index(index, told) })
}

/// The place of the worst record on a stage, -1 for none.
///
/// # Safety
/// `index` is a live handle; `stage` points at its stated length;
/// `out_place` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_scope_index_worst_at_stage_v1(
    index: *const Handle,
    stage: Str<'_>,
    out_place: *mut i64,
) -> i32 {
    let told = |tree: &ScopeIndex| {
        if out_place.is_null() {
            return status::INVALID;
        }
        // SAFETY: `stage` points at its stated length per the contract
        // above.
        let Some(stage) = (unsafe { scope_text(stage) }) else {
            return status::MALFORMED;
        };
        let place = tree.worst_at_stage_placed(stage).map_or(-1, i64::from);
        // SAFETY: `out_place` is writable per the contract above.
        unsafe { *out_place = place };
        status::OK
    };
    // SAFETY: `index` is a live handle per the contract above.
    abi::guarded(status::PANIC, || unsafe { with_index(index, told) })
}

/// One figure at a scope as a measurement, its scope borrowed from `scope`.
///
/// # Safety
/// `index` is a live handle; `scope` points at its stated length; `out` is
/// writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_scope_index_measure_v1(
    index: *const Handle,
    scope: Str<'_>,
    counted: i32,
    now_unix_nanos: i64,
    out: *mut Measurement<'_>,
) -> i32 {
    let told = |tree: &ScopeIndex| {
        if out.is_null() {
            return status::INVALID;
        }
        let Some(kind) = from_wire_counted(counted) else {
            return status::INVALID;
        };
        // SAFETY: `scope` points at its stated length per the contract
        // above.
        let Some(text) = (unsafe { scope_text(scope) }) else {
            return status::MALFORMED;
        };
        let Some(count) = tree.measure(text, kind, now_unix_nanos) else {
            return status::NOT_FOUND;
        };
        let measured = Measurement {
            scope,
            counted: wire_counted(count.counted),
            value: count.value,
            window_start_unix_nanos: count.window_start_unix_nanos,
            window_end_unix_nanos: count.window_end_unix_nanos,
            observed_unix_nanos: count.observed_unix_nanos,
        };
        // SAFETY: `out` is writable per the contract above; its scope is the
        // caller's own, so `out` is cast to that borrow.
        unsafe { out.cast::<Measurement<'_>>().write(measured) };
        status::OK
    };
    // SAFETY: `index` is a live handle per the contract above.
    abi::guarded(status::PANIC, || unsafe { with_index(index, told) })
}

/// What each node declared, as a JSON array by node.
///
/// # Safety
/// `index` is a live handle; `out` has room for `cap` bytes; `out_len` is
/// writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_scope_index_capabilities_v1(
    index: *const Handle,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    let told = |tree: &ScopeIndex| {
        if out_len.is_null() {
            return status::INVALID;
        }
        let declared: Vec<Value> = tree
            .capabilities()
            .into_iter()
            .map(|said| {
                json!({
                    "node": said.node,
                    "roles": said.roles,
                    "capabilities": said.capabilities,
                    "published": said.published,
                    "evidence": said.evidence,
                    "refusal": said.refusal,
                })
            })
            .collect();
        // SAFETY: `out` has room for `cap` bytes; `out_len` is writable.
        unsafe { refuse(&Value::Array(declared).to_string(), out, cap, out_len) };
        status::OK
    };
    // SAFETY: `index` is a live handle per the contract above.
    abi::guarded(status::PANIC, || unsafe { with_index(index, told) })
}

/// What a pattern selects among the index's scopes, as JSON; the refusal,
/// naming `source`, of a wildcard that matches nothing.
///
/// # Safety
/// `index` is a live handle; `pattern` and `source` point at their stated
/// lengths; `out` has room for `cap` bytes; `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_scope_index_select_v1(
    index: *const Handle,
    pattern: Str<'_>,
    source: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    let told = |tree: &ScopeIndex| {
        if out_len.is_null() {
            return status::INVALID;
        }
        // SAFETY: both point at their stated lengths per the contract above.
        let Some([pattern, source]) = (unsafe { texts([pattern, source]) }) else {
            return status::MALFORMED;
        };
        let selected = ScopeSelection::over(tree, pattern, source)
            .map(|chosen| {
                json!({
                    "argument": chosen.argument,
                    "patterned": chosen.patterned,
                    "scopes": chosen.scopes,
                })
                .to_string()
            })
            .map_err(Refusal::NotFound);
        // SAFETY: `out` has room for `cap` bytes; `out_len` is writable.
        unsafe { tell(selected, out, cap, out_len) }
    };
    // SAFETY: `index` is a live handle per the contract above.
    abi::guarded(status::PANIC, || unsafe { with_index(index, told) })
}
