use super::*;
use configure::fixture::test_cluster;

/// A cluster of one node and an Application with `rest` beneath it.
fn cluster(rest: &str) -> (String, String) {
    let known = test_cluster();
    let node = known.node(0).name.clone();
    let text = format!(
        "[service]\ncluster_name = \"{}\"\n\n[nodes.{node}]\n\n\
         [[xmip_applications]]\nname = \"Orders\"\n\n{rest}",
        known.name
    );
    (text, node)
}

fn at<'t>(text: &'t str, problem: &Problem) -> &'t str {
    let [from, to] = problem.at.expect("a place");
    &text[from..to]
}

#[test]
fn a_design_with_nothing_wrong_has_no_problem() {
    let (text, _) = cluster("");
    assert_eq!(problems(&text), []);
}

#[test]
fn an_application_no_node_binds_is_held_to_its_own_rules() {
    let (text, _) = cluster(
        "[[xmip_applications.receive_locations]]\nname = \"Pickup\"\ndepth = \"light\"\n\n\
         [[xmip_applications.subscriptions]]\nid = \"bills\"\nfilter = \"true\"\n\
         destination = { send-port = \"Gone\" }\n",
    );
    let found = problems(&text);
    let place = |name: &str| {
        let is = |one: &&Problem| one.section.last().is_some_and(|last| last == name);
        found.iter().find(is).unwrap_or_else(|| panic!("{found:?}"))
    };
    assert_eq!(found.len(), 2, "{found:?}");
    assert_eq!(place("Pickup").key, ["receive_port"]);
    assert_eq!(at(&text, place("Pickup")), "\"Pickup\"");
    assert_eq!(
        place("bills").section,
        ["xmip_applications", "Orders", "subscriptions", "bills"]
    );
}

#[test]
fn a_slice_that_does_not_read_is_placed_in_the_cluster_s_own_text() {
    let (text, node) = cluster(
        "[[applications]]\nname = \"Orders\"\n\n[[applications.receive_locations]]\n\
         name = \"Pickup\"\naddress = \"/in\"\n",
    );
    let found = problems(&text);
    let said = format!("{}: missing field `node`", configure::PARSE_FAILED);
    let one = found.iter().find(|one| one.said == said);
    let one = one.unwrap_or_else(|| panic!("{found:?}"));
    assert_eq!(one.nodes, [node]);
    assert_eq!(
        one.section,
        ["applications", "Orders", "receive_locations", "Pickup"]
    );
    assert_eq!(one.key, ["node"]);
    assert_eq!(at(&text, one), "\"Pickup\"");
}

#[test]
fn a_node_s_own_table_is_named_and_shown_at_its_value() {
    let known = test_cluster();
    let [one, two] = [0, 1].map(|at| known.node(at).name.clone());
    let text = format!(
        "[service]\ncluster_name = \"{}\"\n\n[nodes.{one}]\n\n\
         [nodes.{two}.service]\nstart = \"é\"\nname = 7\n",
        known.name
    );
    let found = problems(&text);
    assert_eq!(found.len(), 1, "{found:?}");
    assert_eq!(found[0].nodes, [two.as_str()]);
    assert_eq!(found[0].section, ["nodes", two.as_str(), "service"]);
    assert_eq!(found[0].key, ["name"]);
    assert_eq!(at(&text, &found[0]), "7");
}

#[test]
fn a_problem_every_node_has_is_said_once_with_their_names() {
    let known = test_cluster();
    let [one, two] = [0, 1].map(|at| known.node(at).name.clone());
    let text = format!(
        "[service]\ncluster_name = \"{}\"\nname = 7\n\n[nodes.{one}]\n\n[nodes.{two}]\n",
        known.name
    );
    let found = problems(&text);
    assert_eq!(found.len(), 1, "{found:?}");
    assert_eq!(found[0].nodes, [one, two]);
    assert_eq!(found[0].section, ["service"]);
    assert_eq!(at(&text, &found[0]), "7");
}

#[test]
fn a_text_that_is_no_toml_is_one_problem_where_its_reader_stopped() {
    let node = format!("[nodes.{}]", test_cluster().node(0).name);
    let unread = format!("{node}\nx = é\n");
    let open = format!("{node}\r\nx = \"\r\n");
    for text in ["", "[nodes.", &unread, &open] {
        for problem in problems(text) {
            assert!(!problem.said.contains('\n'), "{problem:?}");
            if let Some([from, to]) = problem.at {
                assert!(text.get(from..to).is_some(), "{problem:?}");
            }
        }
    }
    let found = problems(&unread);
    let at = node.len() + "\nx = ".len();
    assert_eq!(found[0].at, Some([at, at]), "{found:?}");
}

#[test]
fn a_name_holding_quotes_and_words_of_a_problem_misleads_nothing() {
    let (text, _) = cluster(
        "[[xmip_applications.receive_locations]]\nname = \"a' names no receive_port 'b\"\n\n\
         [[xmip_applications.receive_locations]]\nname = \"b\"\n",
    );
    let found = problems(&text);
    assert_ne!(found, [] as [Problem; 0]);
    for problem in &found {
        assert_eq!(problem.section.len(), 4, "{problem:?}");
        let name = &problem.section[3];
        assert!(problem.said.contains(&format!("'{name}'")), "{problem:?}");
        let _ = at(&text, problem);
    }
}
