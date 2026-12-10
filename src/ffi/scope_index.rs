//! `xmip_operate.h` section 28.1: a publication's scope tree,
//! `operate::surface::scope_index`, built once and asked by scope, every
//! record answered by its place; what else the tree answers is
//! `scope_index/asked.rs`, and the scope tree's composed rules
//! `scope_index/tree.rs`.
//!
//! In `ffi/`, the one folder of this crate that may hold unsafe code
//! (ADR-0050, amendment 2026-11-16).
#![expect(
    unsafe_code,
    reason = "each export reads the scope tree's handle and what a surface hands over, and \
              writes its answer where it was told"
)]

mod asked;
#[cfg(test)]
mod tests;
mod tree;

use std::sync::Arc;

use abi::ffi::{Str, status};
use abi::operate::publication::Publication as PublicationHandle;
use abi::operate::scope_index::{ScopeIndex as Handle, ScopeIndexFacts, ScopePlaced};
use abi::operate::{HealthEntry, Measurement};
use observe::{Count, HealthRecord};

pub use asked::{
    xmip_scope_index_capabilities_v1, xmip_scope_index_label_v1, xmip_scope_index_list_v1,
    xmip_scope_index_measure_v1, xmip_scope_index_select_v1, xmip_scope_index_worst_at_stage_v1,
};
pub use tree::{xmip_figures_sum_v1, xmip_scope_relative_v1};

use crate::ffi::publication::Read;
use crate::ffi::rule::fill;
use crate::ffi::text::{items, scope_text, texts, with_held};
use crate::surface::scope_index::{Placed, ScopeIndex};
use crate::wire::{from_wire_counted, from_wire_health, wire_health};

/// A scope tree handed across: one holder of the index, which a surface's
/// reading may hold too (section 28.2).
pub(crate) struct Held(pub(crate) Arc<ScopeIndex>);

/// `index` handed across as a handle the caller frees.
pub(crate) fn hand(index: Arc<ScopeIndex>) -> *mut Handle {
    Box::into_raw(Box::new(Held(index))).cast::<Handle>()
}

/// `asking` of the scope tree behind a handle, borrowed no longer than the
/// call; `XMIP_E_INVALID` for a null handle. Every export that asks a tree
/// reads it through this one.
///
/// # Safety
/// `index` is null or a handle this section or section 28.2 handed out and
/// nobody freed.
unsafe fn with_index(index: *const Handle, asking: impl FnOnce(&ScopeIndex) -> i32) -> i32 {
    // SAFETY: per the contract above.
    unsafe { with_held(index, status::INVALID, |held: &Held| asking(&held.0)) }
}

/// Release a scope tree's handle and everything borrowed from it.
///
/// # Safety
/// `index` is null or a handle this section or section 28.2 handed out and
/// nobody freed; nothing borrowed from it is used afterwards.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_scope_index_free_v1(index: *mut Handle) {
    abi::guarded((), || {
        if !index.is_null() {
            // SAFETY: per the contract above, the box this handle was made
            // from, freed once.
            drop(unsafe { Box::from_raw(index.cast::<Held>()) });
        }
    });
}

/// An index built from `records` and `counts`, each record keeping its
/// place, said to be revision `revision` of `source`.
///
/// # Safety
/// `records` and `counts` are null with a zero length or point at their
/// lengths of entries whose strings point at their stated lengths; `source`
/// likewise; `out` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_scope_index_build_v1(
    records: *const HealthEntry<'_>,
    records_len: usize,
    counts: *const Measurement<'_>,
    counts_len: usize,
    revision: u64,
    source: Str<'_>,
    out: *mut *mut Handle,
) -> i32 {
    abi::guarded(status::PANIC, || {
        if out.is_null()
            || (records.is_null() && records_len > 0)
            || (counts.is_null() && counts_len > 0)
        {
            return status::INVALID;
        }
        // SAFETY: `records` points at `records_len` entries per the
        // contract.
        let records = unsafe { items(&records, records_len) };
        // SAFETY: `counts` points at `counts_len` entries per the contract.
        let counts = unsafe { items(&counts, counts_len) };
        // SAFETY: every string handed over points at its stated length per
        // the contract.
        let built = unsafe { read(records, counts, source) };
        let (records, counts, source) = match built {
            Ok(read) => read,
            Err(code) => return code,
        };
        let index = ScopeIndex::build(records, &counts, revision, source);
        // SAFETY: `out` is writable per the contract.
        unsafe { *out = hand(Arc::new(index)) };
        status::OK
    })
}

/// The records, counts and source a build hands over, read; the status to
/// answer where one is not what the header says.
///
/// # Safety
/// Every string of `records`, `counts` and `source` points at its stated
/// length.
unsafe fn read<'a>(
    records: &[HealthEntry<'_>],
    counts: &[Measurement<'_>],
    source: Str<'a>,
) -> Result<(Vec<HealthRecord>, Vec<Count>, &'a str), i32> {
    let mut read = Vec::with_capacity(records.len());

    for entry in records {
        // SAFETY: each entry's strings point at their stated lengths.
        let Some([scope, evidence]) = (unsafe { texts([entry.scope, entry.evidence]) }) else {
            return Err(status::MALFORMED);
        };
        let health = from_wire_health(entry.health).ok_or(status::INVALID)?;
        read.push(HealthRecord {
            scope: scope.to_string(),
            health,
            severity: entry.severity,
            evidence: evidence.to_string(),
            observed_unix_nanos: entry.observed_unix_nanos,
        });
    }

    let mut counted = Vec::with_capacity(counts.len());

    for count in counts {
        // SAFETY: each count's scope points at its stated length.
        let scope = unsafe { scope_text(count.scope) }.ok_or(status::MALFORMED)?;
        counted.push(Count {
            scope: scope.to_string(),
            counted: from_wire_counted(count.counted).ok_or(status::INVALID)?,
            value: count.value,
            window_start_unix_nanos: count.window_start_unix_nanos,
            window_end_unix_nanos: count.window_end_unix_nanos,
            observed_unix_nanos: count.observed_unix_nanos,
        });
    }

    // SAFETY: `source` points at its stated length per the contract.
    let source = unsafe { scope_text(source) }.ok_or(status::MALFORMED)?;
    Ok((read, counted, source))
}

/// An index built from a read publication's records and counts, each record
/// at the place `xmip_publication_records_v1` hands it out.
///
/// # Safety
/// `publication` is a live publication handle; `source` points at its
/// stated length; `out` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_scope_index_of_publication_v1(
    publication: *const PublicationHandle,
    revision: u64,
    source: Str<'_>,
    out: *mut *mut Handle,
) -> i32 {
    let indexed = |read: &Read| {
        if out.is_null() {
            return status::INVALID;
        }
        // SAFETY: `source` points at its stated length per the contract
        // above.
        let Some(source) = (unsafe { scope_text(source) }) else {
            return status::MALFORMED;
        };
        let published = &read.publication;
        let index = ScopeIndex::build(
            published.records.clone(),
            &published.counts,
            revision,
            source,
        );
        // SAFETY: `out` is writable per the contract above.
        unsafe { *out = hand(Arc::new(index)) };
        status::OK
    };
    // SAFETY: `publication` is a live handle per the contract above.
    abi::guarded(status::PANIC, || unsafe {
        with_held(publication, status::INVALID, indexed)
    })
}

/// What an index is: its revision, its records and scopes, when its newest
/// figure was observed, and its source, borrowed.
///
/// # Safety
/// `index` is a live handle; `out` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_scope_index_facts_v1(
    index: *const Handle,
    out: *mut ScopeIndexFacts<'_>,
) -> i32 {
    let told = |tree: &ScopeIndex| {
        if out.is_null() {
            return status::INVALID;
        }
        let facts = ScopeIndexFacts {
            revision: tree.revision,
            leaves: tree.leaves(),
            scopes: tree.scopes(),
            observed_unix_nanos: tree.observed.unwrap_or(0),
            observed: u8::from(tree.observed.is_some()),
            source: Str::new(&tree.source),
        };
        // SAFETY: `out` is writable per the contract above; the source
        // borrows the handle's index, lent until the handle is freed, so
        // `out` is cast to that borrow.
        unsafe { out.cast::<ScopeIndexFacts<'_>>().write(facts) };
        status::OK
    };
    // SAFETY: `index` is a live handle per the contract above.
    abi::guarded(status::PANIC, || unsafe { with_index(index, told) })
}

/// One scope as the index holds it; `XMIP_E_NOT_FOUND` where it holds none.
///
/// # Safety
/// `index` is a live handle; `scope` points at its stated length; `out` is
/// writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_scope_index_placed_v1(
    index: *const Handle,
    scope: Str<'_>,
    out: *mut ScopePlaced<'_>,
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
        match tree.placed(scope) {
            Some(placed) => {
                // SAFETY: `out` is writable per the contract above; what it
                // is lent borrows the handle's index, as for the facts.
                unsafe { out.cast::<ScopePlaced<'_>>().write(wire(&placed)) };
                status::OK
            }
            None => status::NOT_FOUND,
        }
    };
    // SAFETY: `index` is a live handle per the contract above.
    abi::guarded(status::PANIC, || unsafe { with_index(index, told) })
}

/// The scopes directly beneath one, worst first, in the fill shape.
///
/// # Safety
/// `index` is a live handle; `scope` points at its stated length; `out` has
/// room for `cap` entries; `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_scope_index_children_v1(
    index: *const Handle,
    scope: Str<'_>,
    out: *mut ScopePlaced<'_>,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    let told = |tree: &ScopeIndex| {
        if out_len.is_null() {
            return status::INVALID;
        }
        // SAFETY: `scope` points at its stated length per the contract
        // above.
        let Some(scope) = (unsafe { scope_text(scope) }) else {
            return status::MALFORMED;
        };
        let children = tree.children_placed(scope);
        // SAFETY: `out` has room for `cap` entries and `out_len` is writable
        // per the contract above; each entry borrows the handle's index, as
        // for the facts.
        unsafe { fill(children.iter().map(wire), out.cast(), cap, out_len) };
        status::OK
    };
    // SAFETY: `index` is a live handle per the contract above.
    abi::guarded(status::PANIC, || unsafe { with_index(index, told) })
}

/// The six figures as the header lays them out: each value, 0 where none
/// was published, and the bit of each one that was, the first the lowest.
fn six(values: [Option<u64>; 6]) -> ([u64; 6], u8) {
    let published = values
        .iter()
        .enumerate()
        .filter(|(_, value)| value.is_some())
        .fold(0u8, |bits, (kind, _)| bits | (1 << kind));
    (values.map(|value| value.unwrap_or(0)), published)
}

/// A placed scope as the header lays it out, borrowed from the index.
fn wire<'a>(placed: &Placed<'a>) -> ScopePlaced<'a> {
    let mood = |health: Option<observe::Health>| health.map_or(-1, wire_health);
    let ([streams, messages, journeys, bytes, retrying, failed], published) = six(placed.sums);

    ScopePlaced {
        scope: Str::new(placed.scope),
        label: Str::new(placed.label),
        leaves: placed.leaves.as_ptr(),
        leaves_len: placed.leaves.len(),
        own: placed.own.map_or(-1, i64::from),
        mood: mood(placed.mood),
        row_mood: mood(placed.row_mood),
        is_leaf: u8::from(placed.is_leaf),
        is_container: u8::from(placed.is_container),
        begins_stage: u8::from(placed.begins_stage),
        published,
        stage: Str::new(placed.stage),
        streams,
        messages,
        journeys,
        bytes,
        retrying,
        failed,
    }
}
