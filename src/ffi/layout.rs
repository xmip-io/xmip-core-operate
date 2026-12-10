//! `xmip_operate.h` section 8, the layout: where each thing a read
//! publication draws beneath a focus stands on the map, as
//! `observe::topology::layout` says it — the one rule, by role and the order
//! of `[storage] nodes`, never by traffic or a name — so the Web and the
//! Desktop stand every node alike (the owner, 2026-11-12: *We got to
//! straighten out the map. It has to focus on roles*; ADR-0052 and ADR-0056,
//! amendments 2026-11-13). The reader asks it, not the publisher: where
//! things stand depends on what the reader shows. Nothing here touches a
//! running node.
//!
//! In `ffi/`, the one folder of this crate that may hold unsafe code
//! (ADR-0050, amendment 2026-11-16): a surface hands over where to write.
#![expect(
    unsafe_code,
    reason = "the export reads a publication handle and the ids a surface lent, and writes the \
              places where it was told"
)]

use std::collections::{BTreeMap, HashMap};

use abi::ffi::{Str, status};
use abi::operate::publication::{Publication as Handle, TopologyPlace};
use observe::topology::layout::{Place, every_focus, layout};

use crate::ffi::publication::Read;
use crate::ffi::rule::fill;
use crate::ffi::text::{items, scope_text, with_held};
use crate::wire::{wire_band, wire_column};

/// Where each thing beneath `focus` stands — or only the `shown_len` ids
/// `shown` names — in the fill shape, each id borrowed from the publication.
///
/// # Safety
/// `publication` is a live handle; `focus` points at its stated length of
/// readable bytes; `shown` has `shown_len` such strings; `out` has room for
/// `cap` entries; `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_publication_layout_v1(
    publication: *const Handle,
    focus: Str<'_>,
    shown: *const Str<'_>,
    shown_len: usize,
    out: *mut TopologyPlace<'_>,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    let laid_out = |read: &Read| {
        // SAFETY: the caller's contract is this export's, passed on whole;
        // each id borrows the handle's publication, lent until the handle is
        // freed, so `out` is cast to that borrow.
        unsafe { publication_layout(read, focus, (shown, shown_len), out.cast(), cap, out_len) }
    };
    // SAFETY: `publication` is a live handle per the contract above.
    abi::guarded(status::PANIC, || unsafe {
        with_held(publication, status::INVALID, laid_out)
    })
}

/// [`xmip_publication_layout_v1`] over the publication held, within its
/// guard.
///
/// # Safety
/// As [`xmip_publication_layout_v1`].
unsafe fn publication_layout<'r>(
    read: &'r Read,
    focus: Str<'_>,
    (shown, shown_len): (*const Str<'_>, usize),
    out: *mut TopologyPlace<'r>,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller upholds the header's contract on `focus`.
    let Some(focus) = (unsafe { scope_text(focus) }) else {
        return status::MALFORMED;
    };
    // SAFETY: `shown` has `shown_len` strings per the contract.
    let shown = unsafe { items(&shown, shown_len) };
    let mut named = Vec::with_capacity(shown.len());
    for id in shown {
        // SAFETY: each string points at its stated length.
        let Some(id) = (unsafe { scope_text(*id) }) else {
            return status::MALFORMED;
        };
        named.push(id);
    }
    let Some(topology) = read.publication.topology.as_ref() else {
        // SAFETY: `out_len` is writable; nothing is drawn.
        unsafe { fill(core::iter::empty(), out, cap, out_len) };
        return status::OK;
    };
    if named.is_empty() {
        // Every focus laid out once per publication, the first time any is
        // asked: a reader asks each as it reads.
        let laid = read.laid.get_or_init(|| {
            every_focus(topology)
                .into_iter()
                .map(|(focus, places)| (focus, placed(read, places)))
                .collect()
        });
        let places = laid.get(focus).map_or(&[][..], Vec::as_slice);
        // SAFETY: `out` has room for `cap` entries; `out_len` is writable.
        unsafe { fill(crossing(read, places), out, cap, out_len) };
        return status::OK;
    }
    let places = placed(read, layout(topology, focus, &named));
    // SAFETY: `out` has room for `cap` entries; `out_len` is writable.
    unsafe { fill(crossing(read, &places), out, cap, out_len) };
    status::OK
}

/// Where one drawn thing stands as the header lays it out, but for its id:
/// `at` is its place among the publication's nodes, whose id the entry
/// borrows as it is written, so what a handle keeps holds no view of it.
#[derive(Clone, Copy, Debug)]
pub(crate) struct Placed {
    at: usize,
    x: f64,
    y: f64,
    band: i32,
    column: i32,
}

/// Where everything stands beneath every focus of a read publication, made
/// once.
pub(crate) type Laid = BTreeMap<String, Vec<Placed>>;

/// `places` as the header lays them out, each found among the read
/// publication's nodes by an index made once; one it does not draw is left
/// out.
fn placed(read: &Read, places: Vec<Place>) -> Vec<Placed> {
    let drawn = read.drawn.get_or_init(|| {
        let nodes = read.nodes();
        let mut drawn = HashMap::with_capacity(nodes.len());
        for (at, node) in nodes.iter().enumerate() {
            drawn.entry(node.id.clone()).or_insert(at);
        }
        drawn
    });
    places
        .into_iter()
        .filter_map(|place| {
            Some(Placed {
                at: *drawn.get(&place.id)?,
                x: place.x,
                y: place.y,
                band: wire_band(place.band),
                column: wire_column(place.column),
            })
        })
        .collect()
}

/// Each of `placed` as the header's place, its id borrowed from the read
/// publication's node.
fn crossing<'r>(read: &'r Read, placed: &[Placed]) -> impl Iterator<Item = TopologyPlace<'r>> {
    let nodes = read.nodes();
    placed.iter().filter_map(move |place| {
        Some(TopologyPlace {
            id: Str::new(&nodes.get(place.at)?.id),
            x: place.x,
            y: place.y,
            band: place.band,
            column: place.column,
        })
    })
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::ffi::publication::{xmip_publication_free_v1, xmip_publication_read_v1};
    use crate::ffi::text::lent as text;
    use abi::operate::publication::{LayoutFn, band, column};

    #[test]
    fn the_export_has_the_shape_the_binding_declares() {
        let _: LayoutFn = xmip_publication_layout_v1;
    }

    /// A Storage node and a receiving node read through the export stand as
    /// observe lays them out: the receiving one on the path, Xmip Storage
    /// beneath it in the storage band; and only what is shown is laid out.
    #[test]
    fn a_read_publication_stands_its_nodes_by_their_roles() {
        let cluster = configure::fixture::test_cluster();
        let (storing, receiving) = (
            cluster.with_role("storage").name.clone(),
            cluster.with_role("receiving").name.clone(),
        );
        let text_of = format!(
            "node = \"{root}\"\n[topology]\nsource = \"a roll\"\n\
             [[topology.nodes]]\nid = \"cluster\"\nkind = \"cluster\"\n\
             [[topology.nodes]]\nid = \"node/{storing}\"\nparent = \"cluster\"\n\
             kind = \"node\"\nroles = \"storage\"\nplace = 0\n\
             [[topology.nodes]]\nid = \"node/{receiving}\"\nparent = \"cluster\"\n\
             kind = \"node\"\nroles = \"receiving\"\n",
            root = cluster.scope(),
        );
        let mut handle = core::ptr::null_mut();
        let (mut report, mut length) = (vec![0u8; 1024], 0usize);
        // SAFETY: every pointer is this test's own, alive for the call.
        let read = unsafe {
            xmip_publication_read_v1(
                Str::new(&text_of),
                &raw mut handle,
                report.as_mut_ptr(),
                report.len(),
                &raw mut length,
            )
        };
        assert_eq!(
            read,
            status::OK,
            "{}",
            String::from_utf8_lossy(&report[..length])
        );
        let blank = TopologyPlace {
            id: Str::empty(),
            x: -1.0,
            y: -1.0,
            band: -1,
            column: -1,
        };
        let mut places = [blank; 4];
        let mut count = 0usize;
        // SAFETY: a live handle; `places` has room for four.
        let code = unsafe {
            xmip_publication_layout_v1(
                handle,
                Str::new("cluster"),
                core::ptr::null(),
                0,
                places.as_mut_ptr(),
                places.len(),
                &raw mut count,
            )
        };
        assert_eq!((code, count), (status::OK, 2));
        let at = |id: &str| {
            places[..count]
                .iter()
                .find(|place| text(place.id) == id)
                .copied()
                .unwrap_or(blank)
        };
        let (store, take) = (
            at(&format!("node/{storing}")),
            at(&format!("node/{receiving}")),
        );
        assert_eq!(
            (store.band, store.column),
            (band::STORAGE, column::SPANNING)
        );
        assert_eq!((take.band, take.column), (band::PATH, column::RECEIVING));
        assert!(take.y < store.y, "Xmip Storage beneath the path");

        let shown = format!("node/{receiving}");
        let only = [Str::new(&shown)];
        // SAFETY: as above, one id shown.
        let code = unsafe {
            xmip_publication_layout_v1(
                handle,
                Str::new("cluster"),
                only.as_ptr(),
                only.len(),
                places.as_mut_ptr(),
                places.len(),
                &raw mut count,
            )
        };
        // SAFETY: the handle is this test's own, freed once.
        unsafe { xmip_publication_free_v1(handle) };
        assert_eq!((code, count), (status::OK, 1), "only what is shown");
    }
}
