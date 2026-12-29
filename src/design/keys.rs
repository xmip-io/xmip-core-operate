//! The keys a cluster's `cluster.xmip` may hold, table by table, as its
//! readers declare them (ADR-0064, amendment 2026-10-13: every key and value
//! suggested from the one parse, never a copy in a surface).
//!
//! The file is the shared node document at the top
//! ([`configure::XmipConfigurationDocument`]), the same document under each
//! `[nodes.<name>]` with the node's [`configure::cluster::ROLES`], each Xmip
//! Application as its section ([`configure::XmipApplication`]), and each bound
//! Receive Location and Send Port a Location with the node that takes it
//! ([`configure::BoundLocation`]). Every key, kind, word and requirement is read
//! from those types by [`crate::design::shape`]; this file only says where in the
//! file each type is read.

use std::sync::LazyLock;

use serde::{Deserialize, Serialize};

use crate::design::field::beneath;
use crate::design::shape::{Shape, Shapes, shapes};
use configure::binding::BoundLocation;
use configure::cluster::{CAPABILITIES, NODES, ROLES};
use configure::section::SECTIONS;
use configure::{ConfiguredLocation, LocationSettings, XmipApplication, XmipConfigurationDocument};

/// One key a table of the file may hold.
#[derive(Clone, Debug, PartialEq, Eq, Serialize)]
#[expect(
    clippy::struct_field_names,
    reason = "the design's JSON names the field so; renamed, every reader of it changes"
)]
pub struct Key {
    /// The table, by the keys its header writes: `["nodes", "*", "tuning"]`,
    /// `*` standing for any node's name; a list's entries share its path.
    pub table: Vec<String>,
    pub key: String,
    /// As [`Shape::kind`] says it, or `roles`: the role words a node
    /// declares, by comma.
    pub kind: &'static str,
    /// The words a `choice` reads, or the cases a `variant` is keyed by.
    #[serde(skip_serializing_if = "Vec::is_empty")]
    pub choices: Vec<&'static str>,
    /// Whether the table is refused without it.
    pub required: bool,
    /// What it means, where its type says ([`ConfiguredLocation::MEANINGS`],
    /// and a designed Port's or Location's, [`configure::port::MEANINGS`]).
    #[serde(skip_serializing_if = "Option::is_none")]
    pub meaning: Option<&'static str>,
}

/// What stands for any node's name in [`Key::table`].
pub const ANY_NODE: &str = "*";

/// Every key of the cluster's file, read once.
#[must_use]
pub fn keys() -> &'static [Key] {
    static KEYS: LazyLock<Vec<Key>> = LazyLock::new(read);
    &KEYS
}

/// The keys `table`, written as its header writes it, may hold: a node's
/// name matches [`ANY_NODE`].
#[must_use]
pub fn of_table(table: &[String]) -> Vec<&'static Key> {
    keys()
        .iter()
        .filter(|key| {
            key.table.len() == table.len()
                && key
                    .table
                    .iter()
                    .zip(table)
                    .all(|(pattern, step)| pattern == ANY_NODE || pattern == step)
        })
        .collect()
}

fn read() -> Vec<Key> {
    let document = shapes::<XmipConfigurationDocument>();
    // A node declares its roles and its Node capabilities under its own
    // table, never the cluster's shared top: the document's [`ROLES`] and
    // [`CAPABILITIES`] are the slice's copy of them.
    let declared = |key: &Key, at: usize| key.key == ROLES && key.table.len() == at;
    let mut keys: Vec<Key> = listed(&document, &[])
        .into_iter()
        .filter(|key| !declared(key, 0) && (key.key != CAPABILITIES || !key.table.is_empty()))
        .collect();

    keys.push(key(&[], NODES, "free", &[], false));
    let node = [NODES, ANY_NODE];
    keys.extend(
        listed(&document, &node)
            .into_iter()
            .filter(|key| !declared(key, node.len())),
    );
    keys.push(key(&node, ROLES, "roles", &[], false));

    let application = shapes::<XmipApplication>();
    keys.extend(listed(&application, &[SECTIONS]));

    let location = shapes::<ConfiguredLocation>();
    for at in [&[][..], &node[..]] {
        for list in ["receive_locations", "send_ports"] {
            let bound = [at, &["applications", list][..]].concat();
            keys.extend(listed(&location, &bound));
            keys.extend(bound_own(
                &location,
                &bound.iter().map(ToString::to_string).collect::<Vec<_>>(),
            ));
        }
    }
    keys.retain(|entry| {
        entry.key != "from_party"
            || entry.table.last().is_some_and(|table| {
                matches!(table.as_str(), "receive_ports" | "receive_locations")
            })
    });
    keys
}

/// Each table of `shapes` and its keys, beneath `at`.
fn listed(shapes: &Shapes, at: &[&str]) -> Vec<Key> {
    let mut keys = Vec::new();
    for (path, shape) in shapes {
        let table: Vec<String> = at
            .iter()
            .map(ToString::to_string)
            .chain(path.iter().cloned())
            .collect();
        let location = reads_as_location(shape);
        for field in &shape.fields {
            let held = shapes.get(&beneath(path, &[*field]));
            keys.push(Key {
                table: table.clone(),
                key: (*field).to_string(),
                kind: held.map_or("any", kind_of),
                choices: held.map_or_default(|held| held.choices.clone()),
                required: shape.required.contains(field),
                meaning: meaning(location, field),
            });
        }
    }
    keys
}

/// Whether a table of `shape` is read as a Location: it holds a
/// [`ConfiguredLocation`]'s keys, wherever in the file it is.
fn reads_as_location(shape: &Shape) -> bool {
    static LOCATION: LazyLock<Vec<&'static str>> = LazyLock::new(|| {
        shapes::<ConfiguredLocation>()
            .remove(&Vec::new())
            .unwrap_or_default()
            .fields
    });
    !LOCATION.is_empty() && shape.fields == *LOCATION
}

/// What `key` means: a Location's as [`ConfiguredLocation::MEANINGS`] says,
/// where its table is read as one (`location`), and a designed Port's or
/// Location's as [`configure::port::MEANINGS`] says, elsewhere.
fn meaning(location: bool, key: &str) -> Option<&'static str> {
    let meanings: &[(&str, &'static str)] = if location {
        &ConfiguredLocation::MEANINGS
    } else {
        &configure::port::MEANINGS
    };
    meanings
        .iter()
        .find(|(name, _)| *name == key)
        .map(|(_, meaning)| *meaning)
}

fn kind_of(shape: &Shape) -> &'static str {
    if shape.kind.is_empty() {
        "any"
    } else {
        shape.kind
    }
}

fn key(
    table: &[&str],
    key: &str,
    kind: &'static str,
    choices: &[&'static str],
    required: bool,
) -> Key {
    Key {
        table: table.iter().map(ToString::to_string).collect(),
        key: key.to_string(),
        kind,
        choices: choices.to_vec(),
        required,
        meaning: None,
    }
}

/// The keys a bound Location holds beside the Location it flattens: what a
/// [`BoundLocation`] writes that a [`ConfiguredLocation`] does not, each
/// required when the binding does not read without it. Read by writing one
/// and reading it back, since a flattened type names no field of its own.
fn bound_own(location: &Shapes, table: &[String]) -> Vec<Key> {
    let configured = location
        .get(&Vec::new())
        .map_or(&[][..], |shape| shape.fields.as_slice());
    let one = BoundLocation {
        node: String::new(),
        location: ConfiguredLocation {
            connection: None,
            from_party: None,
            external_peer: None,
            encoding: None,
            name: String::new(),
            start: false,
            address: String::new(),
            secret: None,
            party: None,
            contract: None,
            settings: LocationSettings::default(),
            contract_settings: LocationSettings::default(),
            accept: configure::Accept::default(),
            limits: configure::ReceiveLimits::default(),
            prepare: Vec::new(),
            transform: None,
            promote: None,
            demote: None,
            debatch: None,
            correlation: None,
        },
    };
    let Ok(toml::Value::Table(written)) = toml::Value::try_from(&one) else {
        return Vec::new();
    };
    written
        .iter()
        .filter(|(name, _)| !configured.contains(&name.as_str()))
        .map(|(name, value)| {
            let mut without = written.clone();
            without.remove(name);
            Key {
                table: table.to_vec(),
                key: name.clone(),
                kind: if value.is_str() { "text" } else { "any" },
                choices: Vec::new(),
                required: BoundLocation::deserialize(toml::Value::Table(without)).is_err(),
                meaning: None,
            }
        })
        .collect()
}

#[cfg(test)]
mod tests {
    use super::*;

    fn path(steps: &[&str]) -> Vec<String> {
        steps.iter().map(ToString::to_string).collect()
    }

    fn named<'k>(table: &[&str], name: &str) -> &'k Key {
        of_table(&path(table))
            .into_iter()
            .find(|key| key.key == name)
            .unwrap_or_else(|| panic!("no {name} in {table:?}"))
    }

    #[test]
    fn only_receive_tables_offer_a_source_party() {
        for table in ["receive_ports", "receive_locations"] {
            let field = named(&["xmip_applications", table], "from_party");
            assert!(!field.required);
            assert!(
                field
                    .meaning
                    .is_some_and(|meaning| meaning.contains("accept.party"))
            );
        }
        assert!(
            of_table(&path(&["send_locations"]))
                .iter()
                .all(|key| key.key != "from_party")
        );
    }

    #[test]
    fn a_contact_is_offered_with_its_meaning_wherever_one_is_read() {
        for table in [
            &["xmip_applications", "receive_locations"][..],
            &["xmip_applications", "send_ports"],
            &["parties"],
        ] {
            let field = named(table, "contact");
            assert!(!field.required);
            assert!(
                field
                    .meaning
                    .is_some_and(|said| said.contains("Whom to ask"))
            );
        }
    }

    #[test]
    fn every_table_of_the_file_has_its_readers_keys() {
        let node = configure::fixture::test_cluster().node(0).name.clone();

        let start = named(&["receive_locations"], "start");
        assert!(
            start.kind == "boolean" && !start.required,
            "nothing: started"
        );
        assert!(!named(&["receive_locations"], "address").required);
        assert!(!named(&["receive_locations"], "connection").required);
        assert!(
            named(&["receive_locations"], "connection")
                .meaning
                .is_some()
        );
        let connection = &["parties", "connections"];
        for field in ["name", "direction", "transport", "address", "secret"] {
            assert!(named(connection, field).required);
        }
        assert!(
            of_table(&path(&["receive_locations"]))
                .iter()
                .all(|key| key.key != "transport"),
            "the address's scheme chooses the transport"
        );
        for table in [
            path(&["send_locations"]),
            path(&["nodes", &node, "applications", "receive_locations"]),
        ] {
            let secret = of_table(&table).into_iter().find(|key| key.key == "secret");
            let said = secret.and_then(|key| key.meaning).unwrap_or_default();
            assert!(said.contains("never the secret itself"), "{table:?}");
        }
        assert!(named(&["receive_locations"], "address").meaning.is_none());
        assert_eq!(named(&["nodes", &node], "tuning").kind, "free");
        assert_eq!(named(&["nodes", &node], ROLES).kind, "roles");
        let roles = of_table(&path(&["nodes", &node]));
        assert_eq!(roles.iter().filter(|key| key.key == ROLES).count(), 1);
        assert!(
            of_table(&[]).iter().all(|key| key.key != ROLES),
            "no shared roles"
        );
        // A node's Node capabilities, under its own table alone, and what a
        // piece of work requires of them (ADR-0056, amendment 2026-11-24).
        assert!(!named(&["nodes", &node], CAPABILITIES).required);
        assert!(
            of_table(&[]).iter().all(|key| key.key != CAPABILITIES),
            "no shared capabilities"
        );
        for work in ["receive_locations", "work_processes", "send_ports"] {
            let requires = named(&["xmip_applications", work], configure::port::REQUIRES);
            assert!(!requires.required, "{work}: placed as before where absent");
        }
        // Whether a Receive Port, a Receive Location or a Send Port takes
        // large Messages: off where absent, its meaning beside it (open
        // problem 256).
        for taker in ["receive_ports", "receive_locations", "send_ports"] {
            let switch = named(
                &["xmip_applications", taker],
                configure::port::ALLOW_LARGE_MESSAGE,
            );
            assert_eq!(switch.kind, "boolean", "{taker}");
            assert!(!switch.required, "{taker}: off where absent");
            let said = switch.meaning.unwrap_or_default();
            assert!(said.contains("large Messages"), "{taker}: {said}");
        }
        assert!(
            of_table(&path(&["xmip_applications", "work_processes"]))
                .iter()
                .all(|key| key.key != configure::port::ALLOW_LARGE_MESSAGE),
            "a Work Process takes no large Messages"
        );
        // `online` is a Node capability since 2026-11-24, no key of a
        // node's [service].
        assert!(
            of_table(&path(&["nodes", &node, "service"]))
                .iter()
                .all(|key| key.key != "online"),
            "online is a capability"
        );
        let depth = named(&["xmip_applications", "receive_locations"], "depth");
        assert_eq!(depth.kind, "choice");
        assert!(depth.choices.contains(&"context"));
        assert!(!depth.required);
        // The weakest verdict a Location takes, in the words a verdict is
        // written in; never `refused`, which meets nothing.
        for layer in ["transport", "message"] {
            let minimum = named(&["receive_locations", "accept"], layer);
            assert_eq!(minimum.kind, "choice");
            assert!(!minimum.required, "proven where absent");
            let words: Vec<&str> = context::Verified::ALL
                .into_iter()
                .filter(|verdict| *verdict != context::Verified::Refused)
                .map(context::Verified::word)
                .collect();
            assert_eq!(minimum.choices, words);
        }
        let destination = named(&["xmip_applications", "subscriptions"], "destination");
        assert_eq!(destination.kind, "variant");
        assert!(destination.required);
    }

    #[test]
    fn a_bound_location_holds_a_location_and_the_node_that_takes_it() {
        let node = configure::fixture::test_cluster().node(0).name.clone();
        for table in [
            path(&["applications", "receive_locations"]),
            path(&["nodes", &node, "applications", "send_ports"]),
        ] {
            let keys: Vec<_> = of_table(&table)
                .iter()
                .map(|key| key.key.as_str())
                .collect();
            for expected in ["node", "name", "address", "settings"] {
                assert!(keys.contains(&expected), "{table:?}: {keys:?}");
            }
            let node_key = of_table(&table).into_iter().find(|key| key.key == "node");
            assert!(node_key.is_some_and(|key| key.required && key.kind == "text"));
        }
    }

    #[test]
    fn the_designer_offers_an_identitys_mechanism_value_and_direction() {
        let keys = keys();
        let of_parties = |key: &&Key| key.table == ["parties", "identities"];
        let named = |name: &str| {
            keys.iter()
                .filter(of_parties)
                .find(|key| key.key == name)
                .unwrap_or_else(|| panic!("a Party reads {name}"))
        };
        let purpose = named("purpose");
        assert_eq!(purpose.kind, "choice");
        assert_eq!(purpose.choices, ["receive", "send", "both"]);
        assert_eq!(named("mechanism").kind, "text");
        assert_eq!(named("value").kind, "text");
        assert!(!named("secret").required, "a receive identity names none");
        let id = keys
            .iter()
            .find(|key| key.key == "id" && key.table == ["parties"])
            .expect("a Party reads its id");
        assert!(
            !id.required,
            "absent, it is refused in words, not by the reader"
        );
    }
}
