use abi::operate::scope_index::{self as header, Figures, ScopeIndexFacts, list, relative};
use abi::operate::{HealthEntry, Measurement, counted, health};
use observe::{Health, HealthRecord, Publication, Snapshot};

use super::asked::{
    xmip_scope_index_capabilities_v1, xmip_scope_index_label_v1, xmip_scope_index_list_v1,
    xmip_scope_index_measure_v1, xmip_scope_index_select_v1, xmip_scope_index_worst_at_stage_v1,
};
use super::tree::{xmip_figures_sum_v1, xmip_scope_relative_v1};
use super::*;
use crate::ffi::publication::{xmip_publication_free_v1, xmip_publication_read_v1};
use crate::ffi::text::lent as text;

#[test]
fn the_exports_have_the_shapes_the_header_declares() {
    let _: header::ScopeIndexBuildFn = xmip_scope_index_build_v1;
    let _: header::ScopeIndexOfPublicationFn = xmip_scope_index_of_publication_v1;
    let _: header::ScopeIndexFreeFn = xmip_scope_index_free_v1;
    let _: header::ScopeIndexFactsFn = xmip_scope_index_facts_v1;
    let _: header::ScopeIndexPlacedFn = xmip_scope_index_placed_v1;
    let _: header::ScopeIndexChildrenFn = xmip_scope_index_children_v1;
    let _: header::ScopeIndexListFn = xmip_scope_index_list_v1;
    let _: header::ScopeIndexLabelFn = xmip_scope_index_label_v1;
    let _: header::ScopeIndexWorstAtStageFn = xmip_scope_index_worst_at_stage_v1;
    let _: header::ScopeIndexMeasureFn = xmip_scope_index_measure_v1;
    let _: header::ScopeIndexCapabilitiesFn = xmip_scope_index_capabilities_v1;
    let _: header::ScopeIndexSelectFn = xmip_scope_index_select_v1;
    let _: header::ScopeRelativeFn = xmip_scope_relative_v1;
    let _: header::FiguresSumFn = xmip_figures_sum_v1;
}

// The test cluster's first node, its Receive Location and its Send Port,
// each by kind and name (ADR-0027, amendment 2026-12-09).
fn node() -> String {
    configure::fixture::test_cluster().node_scope(0)
}

fn received() -> String {
    format!("{}/ReceiveLocation/tcp", node())
}

fn sent() -> String {
    format!("{}/SendPort/out", node())
}

// An index of two records — fine at the receive Location, holding at the
// Send Location, published in that order — and one count beneath the node.
fn built() -> *mut Handle {
    let (received, sent) = (received(), sent());
    let records = [
        HealthEntry {
            scope: Str::new(&received),
            health: health::FINE,
            severity: 0,
            evidence: Str::empty(),
            observed_unix_nanos: 5,
        },
        HealthEntry {
            scope: Str::new(&sent),
            health: health::HOLDING,
            severity: 70,
            evidence: Str::new("disk full"),
            observed_unix_nanos: 6,
        },
    ];
    let counts = [Measurement {
        scope: Str::new(&received),
        counted: counted::MESSAGES,
        value: 3,
        window_start_unix_nanos: 1,
        window_end_unix_nanos: 9,
        observed_unix_nanos: 9,
    }];
    let mut index = core::ptr::null_mut();
    // SAFETY: two records, one count, each string borrowed for the call.
    let code = unsafe {
        xmip_scope_index_build_v1(
            records.as_ptr(),
            2,
            counts.as_ptr(),
            1,
            4,
            Str::new("t"),
            &raw mut index,
        )
    };
    assert_eq!(code, status::OK);
    index
}

#[test]
fn a_built_index_answers_a_scope_by_its_records_places() {
    let index = built();
    let at = node();
    let mut node = core::mem::MaybeUninit::<ScopePlaced<'_>>::uninit();
    // SAFETY: a live handle; `node` is writable.
    let code = unsafe {
        xmip_scope_index_placed_v1(index, Str::new(&format!("{at}/")), node.as_mut_ptr())
    };
    assert_eq!(code, status::OK);
    // SAFETY: OK wrote it.
    let node = unsafe { node.assume_init() };
    // SAFETY: the places are the index's, `leaves_len` of them.
    let leaves = unsafe { core::slice::from_raw_parts(node.leaves, node.leaves_len) };

    assert_eq!(text(node.scope), at);
    assert_eq!(
        leaves,
        [1, 0],
        "worst first, by the place each was built at"
    );
    assert_eq!((node.own, node.is_container, node.is_leaf), (-1, 1, 0));
    assert_eq!(node.row_mood, wire_health(Health::Holding.rolled()));
    assert_eq!(
        (node.published, node.messages),
        (header::figure::MESSAGES, 3)
    );

    let mut children = [core::mem::MaybeUninit::<ScopePlaced<'_>>::uninit(); 4];
    let mut count = 0;
    // SAFETY: a live handle; room for four entries.
    let code = unsafe {
        xmip_scope_index_children_v1(
            index,
            Str::new(&at),
            children[0].as_mut_ptr(),
            4,
            &raw mut count,
        )
    };
    assert_eq!((code, count), (status::OK, 2));
    // SAFETY: two were written.
    let first = unsafe { children[0].assume_init() };
    assert_eq!(
        text(first.label),
        "Send Port",
        "the worst first, by its kind"
    );
    assert_eq!(text(first.stage), "send");
    assert_eq!(first.begins_stage, 1);

    let test = configure::fixture::test_cluster();
    let absent = format!("{}/node/{}", test.scope(), test.absent());
    let mut unplaced = core::mem::MaybeUninit::<ScopePlaced<'_>>::uninit();
    // SAFETY: as above.
    let missing =
        unsafe { xmip_scope_index_placed_v1(index, Str::new(&absent), unplaced.as_mut_ptr()) };
    assert_eq!(missing, status::NOT_FOUND);

    let mut facts = core::mem::MaybeUninit::<ScopeIndexFacts<'_>>::uninit();
    // SAFETY: a live handle; `facts` is writable.
    let told = unsafe { xmip_scope_index_facts_v1(index, facts.as_mut_ptr()) };
    assert_eq!(told, status::OK);
    // SAFETY: OK wrote it.
    let facts = unsafe { facts.assume_init() };
    assert_eq!(
        (
            facts.revision,
            facts.leaves,
            facts.observed,
            facts.observed_unix_nanos
        ),
        (4, 2, 1, 9)
    );
    assert_eq!(text(facts.source), "t");

    // SAFETY: freed once, nothing borrowed used after.
    unsafe { xmip_scope_index_free_v1(index) };
}

#[test]
fn an_index_lists_labels_measures_and_selects() {
    let index = built();
    let (at, sent) = (node(), sent());
    let cluster = configure::fixture::test_cluster().scope();
    let mut listed = [Str::empty(); 4];
    let mut count = 0;
    // SAFETY: a live handle; room for four.
    let code = unsafe {
        xmip_scope_index_list_v1(
            index,
            list::STAGE_SCOPES,
            Str::new("send"),
            listed.as_mut_ptr(),
            4,
            &raw mut count,
        )
    };
    assert_eq!((code, count), (status::OK, 1));
    assert_eq!(text(listed[0]), format!("{at}/SendPort"));
    // SAFETY: as above.
    let configured = unsafe {
        xmip_scope_index_list_v1(
            index,
            list::CONFIGURED,
            Str::new("send"),
            listed.as_mut_ptr(),
            4,
            &raw mut count,
        )
    };
    assert_eq!(
        (configured, count, text(listed[0])),
        (status::OK, 1, sent.clone())
    );
    let pattern = format!("{cluster}/node/*/SendPort/*");
    // SAFETY: as above.
    let matching = unsafe {
        xmip_scope_index_list_v1(
            index,
            list::MATCHING,
            Str::new(&pattern),
            listed.as_mut_ptr(),
            4,
            &raw mut count,
        )
    };
    assert_eq!((matching, count, text(listed[0])), (status::OK, 1, sent));

    let stage = format!("{at}/SendPort");
    let mut label = Str::empty();
    // SAFETY: a live handle; `label` is writable.
    let labelled = unsafe { xmip_scope_index_label_v1(index, Str::new(&stage), &raw mut label) };
    assert_eq!(labelled, status::OK);
    assert_eq!(text(label), "Send Port");

    let mut place = 0;
    // SAFETY: as above.
    let worst =
        unsafe { xmip_scope_index_worst_at_stage_v1(index, Str::new("send"), &raw mut place) };
    assert_eq!(worst, status::OK);
    assert_eq!(place, 1);

    let received = received();
    let mut measured = core::mem::MaybeUninit::<Measurement<'_>>::uninit();
    // SAFETY: as above.
    let code = unsafe {
        xmip_scope_index_measure_v1(
            index,
            Str::new(&received),
            counted::MESSAGES,
            100,
            measured.as_mut_ptr(),
        )
    };
    assert_eq!(code, status::OK);
    // SAFETY: OK wrote it.
    let measured = unsafe { measured.assume_init() };
    assert_eq!((measured.value, measured.observed_unix_nanos), (3, 9));

    let nothing = format!("{cluster}/nothing*");
    let mut out = vec![0u8; 512];
    let mut len = 0;
    // SAFETY: room for 512 bytes.
    let refused = unsafe {
        xmip_scope_index_select_v1(
            index,
            Str::new(&nothing),
            Str::new("SRC"),
            out.as_mut_ptr(),
            out.len(),
            &raw mut len,
        )
    };
    assert_eq!(refused, status::NOT_FOUND);
    let said = String::from_utf8(out[..len].to_vec()).expect("a refusal should be UTF-8");
    assert!(
        said.starts_with("REFUSED  no scope matches") && said.ends_with("source SRC"),
        "{said}"
    );

    // SAFETY: freed once.
    unsafe { xmip_scope_index_free_v1(index) };
}

#[test]
fn an_index_of_a_publication_keeps_the_order_its_records_are_handed_out() {
    let sent = sent();
    let mut snapshot = Snapshot::new();
    for (scope, health, severity) in [
        (received(), Health::Fine, 0),
        (sent.clone(), Health::Stressed, 40),
    ] {
        snapshot.record_health(HealthRecord {
            scope,
            health,
            severity,
            evidence: String::new(),
            observed_unix_nanos: 1,
        });
    }
    let cluster = configure::fixture::test_cluster().scope();
    let published = Publication::whole("p", &cluster, &snapshot)
        .to_toml()
        .expect("the publication should be written");
    let (mut read, mut index) = (core::ptr::null_mut(), core::ptr::null_mut());
    let mut len = 0;
    // SAFETY: the text is borrowed for the call; `read` and `len` writable.
    let code = unsafe {
        xmip_publication_read_v1(
            Str::new(&published),
            &raw mut read,
            core::ptr::null_mut(),
            0,
            &raw mut len,
        )
    };
    assert_eq!(code, status::OK);
    // SAFETY: a live publication; `index` is writable.
    let indexed =
        unsafe { xmip_scope_index_of_publication_v1(read, 2, Str::new("p"), &raw mut index) };
    assert_eq!(indexed, status::OK);
    // SAFETY: freed once; the index holds what it needs.
    unsafe { xmip_publication_free_v1(read) };

    let worst = |held: &Held| {
        let tree = &held.0;
        let place = tree
            .placed(&sent)
            .and_then(|placed| placed.leaves.first().copied());
        place.map(|at| tree.records()[at as usize].scope.clone())
    };
    // SAFETY: a live index, freed below.
    let worst = unsafe { with_held(index, None, worst) };
    assert_eq!(worst, Some(sent));
    // SAFETY: freed once.
    unsafe { xmip_scope_index_free_v1(index) };
}

#[test]
fn a_scope_s_relatives_and_figures_summed_are_the_tree_s() {
    let ask = |scope: &str, which| {
        let mut out = vec![0u8; 256];
        let mut len = 0;
        // SAFETY: room for 256 bytes.
        let code = unsafe {
            xmip_scope_relative_v1(
                Str::new(scope),
                which,
                out.as_mut_ptr(),
                out.len(),
                &raw mut len,
            )
        };
        assert_eq!(code, status::OK);
        String::from_utf8(out[..len].to_vec()).expect("a relative should be UTF-8")
    };
    let test = configure::fixture::test_cluster();
    let (at, sent) = (node(), sent());
    assert_eq!(ask(&sent, relative::PARENT), format!("{at}/SendPort"));
    assert_eq!(ask(&test.scope(), relative::PARENT), "xmip:///");
    assert_eq!(ask(&sent, relative::NODE_SCOPE), at);
    assert_eq!(
        ask(&sent, relative::NAME),
        format!("node/{}/SendPort/out", test.node(0).name)
    );

    let parts = [
        Figures {
            streams: 2,
            published: header::figure::STREAMS,
            observed: 1,
            observed_unix_nanos: 5,
            ..Figures::default()
        },
        Figures {
            streams: 3,
            failed: 1,
            published: header::figure::STREAMS | header::figure::FAILED,
            ..Figures::default()
        },
    ];
    let mut sum = Figures::default();
    // SAFETY: two parts; `sum` is writable.
    let summed = unsafe { xmip_figures_sum_v1(parts.as_ptr(), 2, &raw mut sum) };
    assert_eq!(summed, status::OK);
    assert_eq!(
        (sum.streams, sum.failed, sum.observed_unix_nanos),
        (5, 1, 5)
    );
    assert_eq!(
        sum.published,
        header::figure::STREAMS | header::figure::FAILED
    );
}
