use abi::operate::{audit, dead_message};
use report::{Data, Kind, Report};

use super::own;

fn names(reports: &[Box<dyn Report>]) -> Vec<&str> {
    reports.iter().map(|held| held.name()).collect()
}

#[test]
fn xmips_own_list_holds_every_report_quick_first() {
    let own = own();
    assert_eq!(
        names(&own),
        [
            "Audit",
            "Dead Message Queue (DMQ)",
            "Throughput and latency",
            "Capacity",
            "Expiring certificates and secrets",
            "Parties",
            "Regulation",
            "Permission, Firewall & Proxy",
            "Security",
            "Resilience",
            "Dependency",
        ]
    );
    let kinds: Vec<Kind> = own.iter().map(|held| held.data().kind()).collect();
    assert_eq!(kinds[..6], [Kind::ExistingData; 6]);
    assert_eq!(kinds[6..], [Kind::Quest; 5]);
}

#[test]
fn every_report_is_available() {
    let own = own();
    let named = |name: &str| {
        own.iter()
            .find(|held| held.name() == name)
            .unwrap_or_else(|| panic!("{name} is listed"))
    };
    let unavailable: Vec<&str> = own
        .iter()
        .filter(|held| !held.data().available())
        .map(|held| held.name())
        .collect();
    assert!(unavailable.is_empty(), "{unavailable:?} are not available");
    for (name, reader) in [
        ("Audit", audit::AUDIT_READ_ENTRYPOINT),
        (
            "Dead Message Queue (DMQ)",
            dead_message::DEAD_MESSAGES_ENTRYPOINT,
        ),
    ] {
        assert!(
            matches!(named(name).data(), Data::Existing(Some(read)) if read == reader),
            "{name} is read by {reader}"
        );
    }
    for read in [
        "Throughput and latency",
        "Capacity",
        "Expiring certificates and secrets",
        "Parties",
    ] {
        assert!(
            matches!(named(read).data(), Data::Read(_)),
            "{read} is read by section 25 itself"
        );
    }
    // The Security, Resilience and Dependency Reports read a cluster's file
    // whole, each a module of its own (ADR-0072, amendment 2026-12-09).
    for probed in [
        "Regulation",
        "Permission, Firewall & Proxy",
        "Security",
        "Resilience",
        "Dependency",
    ] {
        assert!(
            matches!(named(probed).data(), Data::Quest(Some(_))),
            "{probed} is probed by its Quest"
        );
    }
}

#[test]
fn no_report_says_an_installation_meets_anything() {
    for held in &own() {
        for said in [held.name(), held.covers()] {
            let lower = said.to_lowercase();
            // "certified", not "certif": a Report of certificates is no
            // verdict (ADR-0072 clause 8).
            for verdict in ["complian", "conform", "certified"] {
                assert!(!lower.contains(verdict), "'{said}' judges");
            }
        }
    }
}

#[test]
fn what_a_report_covers_is_said_of_the_report_and_never_of_who_named_it() {
    for held in &own() {
        let covers = held.covers();
        assert!(covers.ends_with('.'), "'{covers}' is a sentence");
        // Who decided what is the records'; a surface shows the Report.
        for history in ["the owner", "named by", "2026-"] {
            assert!(!covers.to_lowercase().contains(history), "'{covers}'");
        }
    }
}

#[test]
fn xmips_own_are_carried_into_the_runtime_once_and_listed_by_name() {
    super::carried();
    super::carried();
    let folder = file::temporary::Folder::new("operate-reports-carried");
    let arguments = serde_json::json!({ "directory": folder.display().to_string() });
    let answer = runtime::report::act(
        "list",
        &arguments.to_string(),
        usize::MAX,
        &crate::ffi::audit::program,
    )
    .expect("listed");
    let list: serde_json::Value = serde_json::from_str(&answer).expect("JSON");
    let listed: Vec<&str> = list["reports"]
        .as_array()
        .expect("reports")
        .iter()
        .filter_map(|entry| entry["name"].as_str())
        .collect();
    let own = own();
    let mut expected = names(&own);
    expected.sort_unstable();
    assert_eq!(listed, expected, "once, by name");
}
