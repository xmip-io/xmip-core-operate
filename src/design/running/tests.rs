use std::sync::LazyLock;

use super::*;
use crate::design::edit;
use configure::fixture::test_cluster;
use serde_json::json;

/// Five nodes of the test cluster, in the order of their names.
static NAMES: LazyLock<[String; 5]> =
    LazyLock::new(|| std::array::from_fn(|place| test_cluster().node(place).name.clone()));

fn names() -> [&'static str; 5] {
    NAMES.each_ref().map(String::as_str)
}

/// Two receiving, two processing and one sending node, and one Application
/// no binding binds.
static PLACED_DESIGN: LazyLock<String> = LazyLock::new(|| {
    let [early, late, work, spare, out] = names();
    format!(
        "# keep\n[service]\nname = \"c\"\n\n\
    [nodes.{early}]\nroles = \"receiving\"\n[nodes.{late}]\nroles = \"receiving\"\n\
    [nodes.{work}]\nroles = \"work-processing\"\n[nodes.{spare}]\nroles = \"work-processing\"\n\
    [nodes.{out}]\nroles = \"sending\"\n\n\
    [[xmip_applications]]\nname = \"Orders\"\n\n\
    [[xmip_applications.receive_ports]]\nname = \"In\"\n\n\
    [[xmip_applications.receive_locations]]\nname = \"One\"\nreceive_port = \"In\"\n\n\
    [[xmip_applications.receive_locations]]\nname = \"Two\"\nreceive_port = \"In\"\n\n\
    [[xmip_applications.work_processes]]\nname = \"Approve\"\n\n\
    [[xmip_applications.send_ports]]\nname = \"Out\"\n"
    )
});

fn at(list: &str, name: &str) -> Vec<String> {
    [SECTIONS, "Orders", list, name]
        .map(str::to_string)
        .to_vec()
}

/// The nodes `text` runs the work at `list` and `name` on.
fn nodes(text: &str, list: &str, name: &str) -> Vec<String> {
    let found = runs(text).expect("reads");
    let mut work = found.work.into_iter();
    let work = work.find(|one| one.section == at(list, name));
    work.map_or_default(|one| one.nodes)
}

fn moved(text: &str, list: &str, name: &str, from: Option<&str>, to: Option<&str>) -> String {
    let run = json!({"design":{"run":{"section":at(list, name),"from":from,"to":to}}});
    edit(text, &run.to_string()).expect("moves")
}

#[test]
fn the_first_move_binds_the_rest_where_the_placement_had_them() {
    let [early, late, work, spare, out] = names();
    let before = runs(&PLACED_DESIGN).expect("reads");
    assert!(!before.bound, "{before:?}");
    let stand = before.nodes.iter();
    let stand: Vec<_> = stand
        .map(|one| (one.node.as_str(), one.band, one.column))
        .collect();
    let expected = [early, late, work, spare, out]
        .into_iter()
        .zip([1, 1, 2, 2, 3]);
    let expected: Vec<_> = expected.map(|(node, column)| (node, 1, column)).collect();
    assert_eq!(stand, expected, "as the Topology stands them");
    assert_eq!(nodes(&PLACED_DESIGN, "receive_locations", "One"), [early]);
    assert_eq!(
        nodes(&PLACED_DESIGN, "work_processes", "Approve"),
        [work, spare]
    );

    let text = moved(
        &PLACED_DESIGN,
        "receive_locations",
        "One",
        Some(early),
        Some(late),
    );
    assert!(text.starts_with("# keep"), "{text}");
    assert!(runs(&text).expect("reads").bound, "{text}");
    assert_eq!(nodes(&text, "receive_locations", "One"), [late]);
    assert_eq!(nodes(&text, "receive_locations", "Two"), [late]);
    assert_eq!(nodes(&text, "work_processes", "Approve"), [work, spare]);
    assert_eq!(nodes(&text, "send_ports", "Out"), [out]);
}

#[test]
fn a_work_process_is_moved_added_and_taken_off_node_by_node() {
    let [_, _, work, spare, out] = names();
    let process = |text: &str, from, to| moved(text, "work_processes", "Approve", from, to);
    let off = process(&PLACED_DESIGN, Some(work), None);
    assert_eq!(nodes(&off, "work_processes", "Approve"), [spare]);
    let added = process(&off, None, Some(work));
    assert_eq!(nodes(&added, "work_processes", "Approve"), [spare, work]);
    let joined = process(&added, Some(work), Some(spare));
    assert_eq!(nodes(&joined, "work_processes", "Approve"), [spare]);
    let none = process(&joined, Some(spare), None);
    assert!(!none.contains("applications.work_processes]]\nname = \"Approve\"\nnode"));
    assert_eq!(nodes(&none, "send_ports", "Out"), [out], "{none}");
}

#[test]
fn a_binding_keeps_its_address_and_one_without_a_node_runs_nowhere() {
    let [early, _, _, _, out] = names();
    let text = format!(
        "{}\n[[applications]]\nname = \"Orders\"\n\n\
         [[applications.receive_locations]]\nname = \"One\"\naddress = \"file:///in\" # mine\n\n\
         [[applications.send_ports]]\nname = \"Out\"\nnode = \"{out}\" # here\naddress = \"x\"\n",
        *PLACED_DESIGN
    );
    assert!(runs(&text).expect("reads").bound);
    assert_eq!(
        nodes(&text, "receive_locations", "One"),
        Vec::<String>::new()
    );
    let text = moved(&text, "receive_locations", "One", None, Some(early));
    assert_eq!(nodes(&text, "receive_locations", "One"), [early], "{text}");
    assert!(text.contains("address = \"file:///in\" # mine"), "{text}");
    let text = moved(&text, "send_ports", "Out", Some(out), Some(early));
    assert!(
        text.contains(&format!("node = \"{early}\" # here")),
        "{text}"
    );
    let unfit = runs(&text).expect("reads").unfit;
    assert_eq!(unfit[0].sections, [at("send_ports", "Out")], "{unfit:?}");
}

#[test]
fn what_does_not_run_and_a_node_that_is_not_there_are_refused() {
    let [early, ..] = names();
    let run = |section: &[&str], to: &str| {
        let run = json!({"design":{"run":{"section":section,"to":to}}});
        edit(&PLACED_DESIGN, &run.to_string())
            .expect_err("refused")
            .to_string()
    };
    let one = [SECTIONS, "Orders", "receive_locations", "One"];
    assert!(run(&one, "zz\"]").contains("no node 'zz\"]'"));
    assert!(run(&[SECTIONS, "Orders", "receive_ports", "In"], early).contains("a node runs"));
    assert!(run(&["nodes", early], early).contains("a node runs"));
    assert!(run(&[SECTIONS, "Orders", "receive_locations", "No"], early).contains("no entry"));
}

#[test]
fn a_file_the_placement_cannot_read_says_why_and_one_that_is_no_toml_is_refused() {
    let [early, ..] = names();
    let hostile = format!(
        "applications = 4\n[nodes.{early}]\nroles = \"nonsense\"\n\
                   [[xmip_applications]]\nname = \"O\"\n"
    );
    let found = runs(&hostile).expect("reads");
    assert!(
        found.work.is_empty() && found.refused.len() == 1,
        "{found:?}"
    );
    assert!(runs("[[").is_err());
}
