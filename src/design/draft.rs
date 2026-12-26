//! FFPD edits produce ordinary TOML. Resolution is checked before publication.
//! Other callers retain the stricter edit contract.

use super::entry::{add_entry, walk};
use super::kinds::{Holder, KINDS, Reads, holds};
use super::view_edit::ClusterEdit;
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

/// Receive Locations point to their Port. A Send Port orders its named
/// Locations. Neither gesture supplies an address, node or credential.
pub(super) fn location(root: &mut Table, port: &[String], name: &str) -> Result<(), Refusal> {
    let [section, owner, list, parent] = port else {
        return Err("select a designed Port".into());
    };
    if section != SECTIONS || name.trim().is_empty() {
        return Err("a designed Port and Location name are required".into());
    }
    let table = walk(root, port, false)?;
    match list.as_str() {
        "receive_ports" => {
            let at = [section.clone(), owner.clone(), "receive_locations".into()];
            add_entry(root, &at, name)?["receive_port"] = toml_edit::value(parent.as_str());
        }
        "send_ports" => {
            let locations = table
                .entry("send_locations")
                .or_insert_with(|| toml_edit::value(toml_edit::Array::new()))
                .as_array_mut()
                .ok_or("send_locations must be a list")?;
            if locations.iter().any(|item| item.as_str() == Some(name)) {
                return Err("that Send Location is already in the delivery order".into());
            }
            locations.push(name);
        }
        _ => return Err("select a Receive or Send Port".into()),
    }
    Ok(())
}

#[cfg(test)]
mod tests {

    use crate::design::{edit, views::Views};
    use serde_json::json;

    #[test]
    fn port_drops_keep_the_owner_and_delivery_order() {
        let source = r"
[[xmip_applications]]
name = 'Orders'
[[xmip_applications.receive_ports]]
name = 'In'
[[xmip_applications.send_ports]]
name = 'Out'
send_locations = ['First'] # keep
";
        let attach = |list, parent, name| {
            json!({"design":{"port-location":{
                "port":["xmip_applications","Orders",list,parent],"name":name
            }}})
            .to_string()
        };
        let receive = attach("receive_ports", "In", "External");
        let send = attach("send_ports", "Out", "Second");
        let one = edit(source, &receive).expect("receive");
        let two = edit(&one, &send).expect("send");
        let doc = two.parse::<toml_edit::DocumentMut>().expect("valid TOML");
        let owner = &doc["xmip_applications"][0];
        assert_eq!(
            owner["receive_locations"][0]["receive_port"].as_str(),
            Some("In")
        );
        let order = &owner["send_ports"][0]["send_locations"];
        assert_eq!(order[0].as_str(), Some("First"));
        assert_eq!(order[1].as_str(), Some("Second"));
        assert!(two.contains("# keep"));
        assert!(edit(&two, &send).is_err());
        assert!(edit(&two, &receive).is_err());
        assert!(edit(source, &attach("send_ports", "Missing", "X")).is_err());
    }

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
        let cluster = configure::fixture::test_cluster();
        let node = &cluster.with_role("sending").name;
        let text = format!("[service]\nshort_name='Test'\n[nodes.{node}]\nroles='sending'\n");
        let section = ["nodes", node, "send_locations"];
        let add = json!({"add-entry":{"section":section,"name":"Out"}});
        let incomplete = edit(&text, &json!({"design":add}).to_string()).expect("editable");
        assert_ne!(runtime::start::validate(&incomplete).len(), 0);
        let place = file::temporary::Folder::new("unresolved-design");
        let authority = place.join("authority");
        let signed = runtime::signed::sliced_signed(&incomplete, node, None, Some(&authority));
        assert!(signed.is_err());
        assert!(!authority.exists());
        let fix = json!({"set":{"section":["nodes",node,"send_locations","Out"],
            "key":["address"], "value":"'file:///out'"}});
        let changed = edit(&incomplete, &json!({"design":fix}).to_string()).expect("address");
        let sliced = configure::slice(&changed, node).expect("slice");
        assert!(configure::parse_toml(&sliced).is_ok(), "{sliced}");
    }
}
