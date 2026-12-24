//! FFPD edits produce ordinary TOML. Resolution is checked before publication.
//! Other callers retain the stricter edit contract.

use super::kinds::{Holder, KINDS, Reads, holds};
use super::view_edit::{ClusterEdit, add_entry};
use crate::Refusal;
use configure::section::SECTIONS;
use toml_edit::Table;

#[derive(serde::Deserialize)]
#[serde(deny_unknown_fields)]
pub(super) struct Design {
    pub design: ClusterEdit,
}

pub(super) fn list(reads: &Reads) -> Option<&'static str> {
    match reads {
        Reads::List(list) if holds(Holder::Application, list) => Some(list),
        _ => None,
    }
}

/// A Port may be the first artifact. The owner and artifact are one edit.
pub(super) fn start(root: &mut Table, owner: &str, kind: &str, name: &str) -> Result<(), Refusal> {
    let list = KINDS
        .iter()
        .find(|(key, _, _)| *key == kind)
        .and_then(|(_, _, reads)| list(reads))
        .ok_or("select an artifact that can start a design section")?;
    add_entry(root, &[SECTIONS.into()], owner)?;
    add_entry(root, &[SECTIONS.into(), owner.into(), list.into()], name)?;
    Ok(())
}

#[cfg(test)]
mod tests {

    use crate::design::{edit, views::Views};
    use serde_json::json;

    #[test]
    fn start_with_an_artifact_and_reopen_ordinary_toml() {
        for kind in [
            "receive-port",
            "send-port",
            "receive-location",
            "send-location",
            "transformation",
            "work-process",
        ] {
            let text = "# keep this comment\n[service]\nshort_name = \"Demo\"\n";
            let snapshot = Views::of(text).expect("views");
            let view = snapshot
                .views
                .iter()
                .find(|item| item.kind == kind)
                .expect("offered");
            let change = if view.starts_section {
                json!({"start-section":{"kind":kind,"owner":"Orders","name":"First"}})
            } else {
                json!({"add-entry":{"section":view.places[0].section,"name":"First","values":[]}})
            };
            let request = json!({"design":change}).to_string();
            let edited = edit(text, &request).expect("design");
            assert!(edited.starts_with("# keep this comment"));
            assert!(!edited.contains("draft"));
            let read = Views::of(&edited).expect("reopens");
            assert!(
                read.views.iter().any(|item| item.kind == kind
                    && item.entries.iter().any(|entry| entry.name == "First")),
                "{edited}"
            );
            assert!(edit(&edited, &request).is_err());
        }
    }

    #[test]
    fn a_missing_address_is_editable_but_refused_before_signing() {
        let text = "[service]\nshort_name='Test'\n[nodes.worker]\nroles='sending'\n";
        let section = ["nodes", "worker", "send_locations"];
        let add = json!({"add-entry":{"section":section,"name":"Out"}});
        let incomplete = edit(text, &json!({"design":add}).to_string()).expect("editable");
        assert!(!runtime::start::validate(&incomplete).is_empty());
        let place = file::temporary::Folder::new("unresolved-design");
        let authority = place.join("authority");
        let signed = runtime::signed::sliced_signed(&incomplete, "worker", None, Some(&authority));
        assert!(signed.is_err());
        assert!(!authority.exists());
        let fix = json!({"set":{"section":["nodes","worker","send_locations","Out"],
            "key":["address"], "value":"'file:///out'"}});
        let changed = edit(&incomplete, &json!({"design":fix}).to_string()).expect("address");
        let sliced = configure::slice(&changed, "worker").expect("slice");
        assert!(configure::parse_toml(&sliced).is_ok(), "{sliced}");
    }
}
