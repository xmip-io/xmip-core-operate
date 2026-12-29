use std::assert_matches;

use super::*;
use configure::fixture::test_cluster;
use file::temporary::Folder;

fn cluster(rest: &str) -> (String, [String; 2]) {
    let known = test_cluster();
    let nodes = [0, 1].map(|at| known.node(at).name.clone());
    let text = format!(
        "[service]\ncluster_name = \"{}\"\n\n[nodes.{}]\n\n[nodes.{}]\n\n{rest}",
        known.name, nodes[0], nodes[1]
    );
    (text, nodes)
}

const UNFINISHED: &str = "[[xmip_applications]]\nname = \"Orders\"\n\n\
                          [[xmip_applications.receive_locations]]\nname = \"Pickup\"\n";

#[test]
fn a_design_with_a_problem_left_writes_nothing_and_says_how_many() {
    let own = Folder::new("operate-publish-refused");
    let (text, _) = cluster(UNFINISHED);
    let target = Target {
        directory: &own.join("slices"),
        authority: Some(&own.join("authority")),
        places_authority: true,
    };
    let refused = publish(&text, &target, |_| Ok(())).expect_err("unfinished");
    let left = check::problems(&text).len();
    assert!(
        refused.to_string().contains(&format!("{left} problem")),
        "{refused}"
    );
    assert_matches!(std::fs::exists(target.directory), Ok(false));
}

#[test]
fn a_whole_design_gives_every_node_its_signed_slice() {
    let own = Folder::new("operate-publish-whole");
    let (text, nodes) = cluster("");
    let target = Target {
        directory: &own.join("slices"),
        authority: Some(&own.join("authority")),
        places_authority: true,
    };
    let written = publish(&text, &target, |_| Ok(())).expect("published");
    assert_eq!(written, nodes);
    for node in &nodes {
        let folder = target.directory.join(node);
        let slice = std::fs::read_to_string(folder.join(SLICE)).expect("a slice");
        let anchor = runtime::signed::anchor(&folder.join(SLICE)).expect("its authority");
        let (_, signature) = runtime::signed::verified(&slice, &anchor).expect("verifies");
        assert_eq!(&signature.node, node);
    }
}

#[test]
fn a_caller_not_allowed_and_a_target_without_the_authority_get_nothing() {
    let own = Folder::new("operate-publish-held");
    let (text, nodes) = cluster("");
    let directory = own.join("slices");
    let target = Target {
        directory: &directory,
        authority: Some(&own.join("authority")),
        places_authority: false,
    };
    let denied = publish(&text, &target, |_| Err("Developer required".to_string()));
    assert_matches!(denied, Err(Refusal::Auth(_)));
    assert_matches!(publish(&text, &target, |_| Ok(())), Err(Refusal::State(_)));
    let another = directory.join(&nodes[0]).join(AUTHORITY);
    std::fs::create_dir_all(&another).expect("a folder");
    std::fs::write(another.join(CERTIFICATE), "another's").expect("written");
    assert_matches!(publish(&text, &target, |_| Ok(())), Err(Refusal::State(_)));
    for node in &nodes {
        assert_matches!(std::fs::exists(directory.join(node).join(SLICE)), Ok(false));
    }
}

#[test]
fn no_node_s_name_and_no_part_of_a_path_leads_out_of_the_folder() {
    for name in ["", ".", "..", "../up", "/root", "a/b", "a\\b", "C:"] {
        assert_matches!(folder(name), Err(Refusal::Invalid(_)), "{name}");
    }
    let target = Target {
        directory: Path::new("slices"),
        authority: None,
        places_authority: true,
    };
    let refused = publish(&cluster("").0, &target, |_| Ok(()));
    assert_matches!(refused, Err(Refusal::Invalid(said)) if said.contains("full path"));
    let slice = "[service]\nnode_name = \"any\"\n";
    let refused = publish(slice, &target, |_| Ok(()));
    assert_matches!(refused, Err(Refusal::Invalid(said)) if said == NOT_A_CLUSTER);
}
