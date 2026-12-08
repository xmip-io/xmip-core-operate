//! What a designer offers to set on an entry (ADR-0064, amendment
//! 2026-10-22): every key its table may hold and does not write yet, with
//! its kind, whether it is required, and the words or names it may take.
//!
//! The keys are configure's readers' own ([`crate::design::keys`]); a
//! reference's names are what the file declares where it looks
//! ([`crate::design::references`]) — a Party for a Location's `accept`, the
//! calls a Port or Location may attach at its stage, the units of a module
//! that fit a call; and the words of what configure does not own —
//! `[tuning]`'s keys and the role words — are handed in by the runtime that
//! owns them ([`crate::design::views::Views::offering`]). The VS Code
//! designer and the Operation Desktop's Configure page both draw this list
//! and hold no rule.

use std::collections::BTreeSet;

use serde::Serialize;
use xcore::settings::Settings;

use crate::design::keys::{Key, of_table};
use crate::design::references::Reference;
use crate::design::views::{Entry, Views};
use crate::design::written::Written;

/// One key an entry may be given.
#[derive(Clone, Debug, PartialEq, Eq, Serialize)]
pub struct Offered {
    pub key: String,
    /// As the key's reader says it: `text`, `boolean`, `choice`, `roles`,
    /// … or, in `[tuning]`, the declaration's kind.
    pub kind: &'static str,
    pub required: bool,
    /// The words or names its value may take; empty where any value of
    /// its kind may be written.
    pub choices: Vec<String>,
    /// What it means, where its declaration says.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub meaning: Option<&'static str>,
    /// For an array of unnamed tables, such as a Party's `identities`: the
    /// keys one element holds, each added together as one element.
    #[serde(skip_serializing_if = "Vec::is_empty")]
    pub elements: Vec<Offered>,
}

/// What `entry` may be given, in the file whose tables are `written` and
/// whose names are `references`.
pub(crate) fn offered(
    entry: &Entry,
    written: &[Written],
    references: &[Reference],
    tuning: Option<&Settings>,
    roles: &[&str],
) -> Vec<Offered> {
    let set: BTreeSet<&str> = entry
        .fields
        .iter()
        .filter_map(|field| field.key.first().map(String::as_str))
        .collect();
    let table = table_of(entry, written);

    if tuned(&table) {
        return tuning
            .into_iter()
            .flat_map(|declared| declared.settings.iter())
            .filter(|setting| !set.contains(setting.name))
            .map(|setting| Offered {
                key: setting.name.to_string(),
                kind: setting.kind.word(),
                required: false,
                choices: Vec::new(),
                meaning: Some(setting.meaning),
                elements: Vec::new(),
            })
            .collect();
    }

    of_table(&table)
        .into_iter()
        .filter_map(|key| {
            let mut elements = Vec::new();
            if key.kind == "list" {
                // A list of entries, each named, is added as an entry; a list
                // of unnamed tables is added to element by element.
                let within = [table.clone(), vec![key.key.clone()]].concat();
                let held = of_table(&within);
                if held
                    .iter()
                    .any(|inner| crate::design::field::NAMED_BY.contains(&inner.key.as_str()))
                {
                    return None;
                }
                elements = held
                    .into_iter()
                    .map(|inner| Offered {
                        key: inner.key.clone(),
                        kind: inner.kind,
                        required: inner.required,
                        choices: inner.choices.iter().map(ToString::to_string).collect(),
                        meaning: inner.meaning,
                        elements: Vec::new(),
                    })
                    .collect();
            } else if set.contains(key.key.as_str()) {
                return None;
            }
            Some(Offered {
                key: key.key.clone(),
                kind: key.kind,
                required: key.required,
                choices: choices(entry, key, references, roles),
                meaning: key.meaning,
                elements,
            })
        })
        .collect()
}

/// The names a reference at `key` of `entry` may take, its words, or the
/// role words.
fn choices(entry: &Entry, key: &Key, references: &[Reference], roles: &[&str]) -> Vec<String> {
    let named: BTreeSet<&String> = references
        .iter()
        .filter(|reference| {
            reference.holder == entry.section && reference.key.first() == Some(&key.key)
        })
        .flat_map(|reference| &reference.choices)
        .collect();
    if !named.is_empty() {
        return named.into_iter().cloned().collect();
    }
    let words: &[&str] = if key.kind == "roles" {
        roles
    } else {
        &key.choices
    };
    words.iter().map(ToString::to_string).collect()
}

/// The table `entry` is, by the keys its header writes, as [`of_table`]
/// lists keys by; its section where the file writes it nowhere yet.
fn table_of(entry: &Entry, written: &[Written]) -> Vec<String> {
    written
        .iter()
        .find(|table| table.section == entry.section)
        .map_or_else(|| entry.section.clone(), |table| table.table.clone())
}

/// Whether `table` is a `[tuning]`, whose keys the runtime declares.
fn tuned(table: &[String]) -> bool {
    table.last().map(String::as_str) == Some("tuning")
}

/// Each value `entry` writes, given what its key means from the same
/// declarations its offer reads: configure's keys ([`of_table`]), and in
/// `[tuning]` the runtime's `tuning`. A key no declaration explains is
/// left without.
fn explain(entry: &mut Entry, written: &[Written], tuning: Option<&Settings>) {
    let table = table_of(entry, written);
    for field in &mut entry.fields {
        let Some((key, within)) = field.key.split_last() else {
            continue;
        };
        field.meaning = if tuned(&table) {
            tuning
                .into_iter()
                .flat_map(|declared| declared.settings.iter())
                .find(|setting| within.is_empty() && key == setting.name)
                .map(|setting| setting.meaning)
        } else {
            of_table(&[table.as_slice(), within].concat())
                .into_iter()
                .find(|declared| &declared.key == key)
                .and_then(|declared| declared.meaning)
        };
    }
}

impl Views {
    /// The views with each entry given what it may be set, and each value
    /// it writes what its key means: `tuning` the runtime's declaration of
    /// `[tuning]`, `roles` the role words.
    #[must_use]
    pub fn offering(mut self, tuning: Option<&Settings>, roles: &[&str]) -> Self {
        for view in &mut self.views {
            for entry in &mut view.entries {
                entry.offered = offered(entry, &self.written, &self.references, tuning, roles);
                explain(entry, &self.written, tuning);
            }
        }
        self
    }
}

#[cfg(test)]
mod tests {
    use configure::port::ALLOW_LARGE_MESSAGE;
    use runtime::tuning::TUNING;

    use crate::design::views::tests::written;
    use crate::design::views::{Entry, Views};

    #[test]
    fn an_entry_is_offered_what_it_does_not_write_with_its_words_and_names() {
        let (text, first, _) = written();
        let text = format!(
            "{text}\n[[parties]]\nid = \"0192f000-0000-7000-8000-000000000001\"\n\
             name = \"partner\"\nidentities = []\n"
        );
        let views = Views::of(&text)
            .expect("reads")
            .offering(None, &["work-processing"]);
        let entry = |kind: &str, name: &str| {
            let view = views
                .views
                .iter()
                .find(|view| view.kind == kind)
                .expect(kind);
            view.entries
                .iter()
                .find(|entry| entry.name == name)
                .expect(name)
                .clone()
        };

        let drop = entry("receive-location", "drop");
        let keys: Vec<_> = drop.offered.iter().map(|o| o.key.as_str()).collect();
        assert!(
            keys.contains(&"secret") && !keys.contains(&"address"),
            "{keys:?}"
        );
        let secret = drop.offered.iter().find(|o| o.key == "secret");
        assert!(secret.is_some_and(|o| o.meaning.is_some()), "its meaning");
        let node = entry("node", &first);
        let roles = node
            .offered
            .iter()
            .find(|o| o.key == "roles")
            .expect("roles");
        assert_eq!(roles.choices, ["work-processing"]);
        let location = entry("receive-location", "OrdersIn");
        let depth = location.offered.iter().find(|o| o.key == "depth");
        assert!(depth.is_none(), "written");
    }

    /// A key written is explained as an offered one is, from the same
    /// declaration: the large Message switch on a Send Port by configure's
    /// meaning, a `[tuning]` key by the runtime's (open problem 256).
    #[test]
    fn a_value_written_says_what_its_key_means_as_an_offer_does() {
        let (text, _, _) = written();
        let text = text
            .replace(
                "name = \"Billing\"\n",
                "name = \"Billing\"\nallow_large_message = true\n",
            )
            .replace("segments = 44\n", "segments = 44\nlarge_threads = 8\n");
        let views = Views::of(&text).expect("reads").offering(Some(TUNING), &[]);
        let entry = |kind: &str, name: &str| {
            views
                .views
                .iter()
                .filter(|view| view.kind == kind)
                .flat_map(|view| &view.entries)
                .find(|entry| entry.name == name)
                .expect(name)
                .clone()
        };
        let of_written = |entry: &Entry, key: &str| {
            entry
                .fields
                .iter()
                .find(|field| field.key == [key])
                .expect(key)
                .meaning
        };
        let of_offered = |entry: &Entry, key: &str| {
            entry
                .offered
                .iter()
                .find(|offer| offer.key == key)
                .expect(key)
                .meaning
        };

        let billing = entry("send-port", "Billing");
        let switch = of_written(&billing, ALLOW_LARGE_MESSAGE).unwrap_or_default();
        assert!(switch.contains("large Messages"), "{switch}");
        assert_eq!(of_written(&billing, "name"), None, "a name says nothing");
        let port = entry("receive-port", "Orders");
        assert_eq!(of_offered(&port, ALLOW_LARGE_MESSAGE), Some(switch));

        let tuning = entry("cluster", "tuning");
        let threads = of_written(&tuning, "large_threads").unwrap_or_default();
        assert!(threads.contains("large lane"), "{threads}");
        let chunks = of_offered(&tuning, "large_chunks_per_thread").unwrap_or_default();
        assert!(chunks.contains("large Messages"), "{chunks}");
    }
}
