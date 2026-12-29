//! What stands between a cluster's file and its publication: the runtime's
//! own check of every node's slice and configure's of every Xmip
//! Application, each problem with where in the file it is put right.
//!
//! Nothing is judged here. The slices are checked by
//! [`runtime::start::validate`], as starting a node by one is, and an
//! Application by `XmipApplication::problems`, which a node binding it is
//! held to: here also where no node binds it yet. A problem is one sentence;
//! where it belongs is found by the entry it names in quotes, among the
//! entries and keys the views hold ([`Views`]), or, where a slice does not
//! read, by the table its reader stopped in.

use configure::section::{ApplicationSection, SECTIONS};
use configure::{DocumentKind, document_kind};
use node::NodeRole;
use runtime::tuning::TUNING;
use serde::Serialize;

use crate::design::offered::{Offered, offered};
use crate::design::views::Views;
use crate::design::written::{Written, written};

/// One problem, and where the file is changed to be rid of it.
#[derive(Clone, Debug, Default, PartialEq, Eq, Serialize)]
pub struct Problem {
    pub said: String,
    /// The nodes whose slice has it; empty where it is the whole file's.
    pub nodes: Vec<String>,
    /// The table it is in, by the path the views name it by; empty where the
    /// sentence names none.
    pub section: Vec<String>,
    /// The key it asks for, written there or not; empty where it asks for
    /// none.
    pub key: Vec<String>,
    /// The bytes it is shown at; none where it is shown at the file's start.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub at: Option<[usize; 2]>,
}

/// Everything wrong with the document `text`: empty when every node of it
/// can be given its slice.
#[must_use]
pub fn problems(text: &str) -> Vec<Problem> {
    let mut found = Vec::new();
    match document_kind(text) {
        DocumentKind::Node => {
            for said in runtime::start::validate(text) {
                add(&mut found, said, "", text);
            }
        }
        DocumentKind::Cluster => match configure::slices(text) {
            Ok(slices) => {
                for (node, slice) in &slices {
                    for said in runtime::start::validate(slice) {
                        add(&mut found, said, node, slice);
                    }
                }
            }
            Err(said) => add(&mut found, said, "", text),
        },
    }
    for said in unbound(text) {
        add(&mut found, said, "", text);
    }
    if !found.is_empty() {
        locate(&mut found, text);
    }
    once_each(found)
}

/// The problems of every Xmip Application the file holds, in the words a
/// node binding it is refused in.
fn unbound(text: &str) -> Vec<String> {
    let table: toml::Table = text.parse().unwrap_or_default();
    let sections = table.get(SECTIONS).and_then(toml::Value::as_array);
    let mut found = Vec::new();
    for section in sections
        .into_iter()
        .flatten()
        .filter_map(toml::Value::as_table)
    {
        let section = ApplicationSection(section.clone());
        match section.application() {
            Ok(design) => found.extend(
                design
                    .problems()
                    .into_iter()
                    .map(|said| format!("Xmip Application '{}': {said}", design.name)),
            ),
            Err(said) => found.push(said),
        }
    }
    found
}

/// `said` of `node`'s document `slice` among `found`.
fn add(found: &mut Vec<Problem>, said: String, node: &str, slice: &str) {
    let mut problem = Problem {
        said,
        nodes: Some(node)
            .filter(|node| !node.is_empty())
            .map(String::from)
            .into_iter()
            .collect(),
        ..Problem::default()
    };
    if problem.said.starts_with(configure::PARSE_FAILED) {
        unread(&mut problem, node, slice);
    }
    found.push(problem);
}

/// Each problem of `found` once, with every node that has it.
fn once_each(found: Vec<Problem>) -> Vec<Problem> {
    let mut every: Vec<Problem> = Vec::new();
    for problem in found {
        let same = |one: &&mut Problem| one.said == problem.said && one.section == problem.section;
        let Some(held) = every.iter_mut().find(same) else {
            every.push(problem);
            continue;
        };
        for node in problem.nodes {
            if !held.nodes.contains(&node) {
                held.nodes.push(node);
            }
        }
    }
    every
}

/// A document its reader stopped in: the last line of what it says, which is
/// the reason, and the table and key of `slice` it stopped at, as the slice
/// writes them. Where the text is no TOML no table is known, and the place is
/// the reader's own.
fn unread(problem: &mut Problem, node: &str, slice: &str) {
    let number = |after: &str| -> Option<usize> {
        let (_, rest) = problem.said.split_once(after)?;
        let digits = rest.split(|one: char| !one.is_ascii_digit()).next()?;
        digits.parse().ok()
    };
    let stopped = number("at line ").zip(number("column "));
    let offset = stopped.and_then(|(line, column)| {
        let start: usize = slice
            .split_inclusive('\n')
            .take(line.saturating_sub(1))
            .map(str::len)
            .sum();
        let rest = slice.get(start..)?.lines().next()?;
        let within = rest.char_indices().nth(column.saturating_sub(1));
        Some(start + within.map_or(rest.len(), |(at, _)| at))
    });
    let why = problem.said.lines().rfind(|line| !line.trim().is_empty());
    let why = why.unwrap_or_default().trim().to_string();
    if !why.starts_with(configure::PARSE_FAILED) {
        problem.said = format!("{}: {why}", configure::PARSE_FAILED);
    }
    let Some(offset) = offset else { return };
    let Ok(tables) = written(slice) else {
        problem.at = Some([offset, offset]);
        return;
    };
    let opened = tables
        .iter()
        .filter(|one| one.header.is_some_and(|[start, _]| start <= offset))
        .max_by_key(|one| one.header);
    let Some(table) = opened else { return };
    problem.section.clone_from(&table.section);
    let held = table
        .keys
        .iter()
        .rfind(|key| key.at[0] <= offset && offset <= key.value[1]);
    problem.key = held
        .map(|key| key.key.clone())
        .or_else(|| Some(vec![why.split('`').nth(1)?.to_string()]))
        .unwrap_or_default();
    // The node's own table is where the file writes it, where it does.
    if !node.is_empty() {
        problem.section.splice(
            0..0,
            [configure::cluster::NODES.to_string(), node.to_string()],
        );
    }
}

/// Each of `found` given its table, key and bytes in the file `text`.
fn locate(found: &mut [Problem], text: &str) {
    let Ok(views) = Views::of(text) else { return };

    for problem in found {
        if problem.section.is_empty() {
            named(problem, &views);
        } else if !views
            .written
            .iter()
            .any(|one| one.section == problem.section)
        {
            // The cluster's, which every slice repeats.
            problem.section.drain(..2.min(problem.section.len()));
        }
        problem.at = place(problem, &views.written).or(problem.at);
    }
}

/// The table `problem` names in quotes, and the key it asks of it: of the
/// tables it names, the one within the Application it names, first named,
/// called by its kind, holding a key it asks for.
fn named(problem: &mut Problem, views: &Views) {
    let said = &problem.said;
    // An Application's problem opens with the Application, not its subject.
    let subject = said.find("': ").map_or(0, |at| at + 3);
    let mut best: Option<(Rank, &Written, Vec<String>)> = None;
    for table in &views.written {
        let Some(name) = table.section.get(1..).and_then(<[_]>::last) else {
            continue;
        };
        let quoted = format!("'{name}'");
        let place = said[subject..].find(&quoted).map(|at| at + subject);
        let Some(at) = place
            .or_else(|| said.find(&quoted))
            .filter(|_| !name.is_empty())
        else {
            continue;
        };
        let entry = views.views.iter().find_map(|view| {
            let mut entries = view.entries.iter();
            Some((
                view.title,
                entries.find(|one| one.section == table.section)?,
            ))
        });
        let within = match &table.section[..] {
            [.., application, _, _] => said.contains(&format!("'{application}'")),
            _ => false,
        };
        let offered = entry.map_or_else(Vec::new, |(_, entry)| {
            let (written, references) = (&views.written, &views.references);
            offered(entry, written, references, Some(TUNING), &NodeRole::WORDS)
        });
        let key = asked(table, &offered, &said.replace(&quoted, "''"));
        let rank = Rank {
            within,
            first: std::cmp::Reverse(at),
            called: entry.is_some_and(|(title, _)| said.contains(&format!("{title} {quoted}"))),
            key: key.last().map_or(0, String::len),
            designed: table.section[0] == SECTIONS,
        };
        if best.as_ref().is_none_or(|(held, ..)| rank > *held) {
            best = Some((rank, table, key));
        }
    }
    if let Some((_, table, key)) = best {
        problem.section.clone_from(&table.section);
        problem.key = key;
    }
}

/// How well a table fits a sentence naming it, the first that differs
/// deciding.
#[derive(PartialEq, Eq, PartialOrd, Ord)]
struct Rank {
    within: bool,
    first: std::cmp::Reverse<usize>,
    called: bool,
    key: usize,
    designed: bool,
}

/// The longest key `table` writes, or is `offered`, that `said` has as a
/// word.
fn asked(table: &Written, offered: &[Offered], said: &str) -> Vec<String> {
    let words: Vec<&str> = said
        .split(|one: char| !one.is_alphanumeric() && one != '_')
        .collect();
    let offered = offered.iter().map(|one| std::slice::from_ref(&one.key));
    let held = table.keys.iter().map(|one| &one.key[..]);
    let word = |key: &&[String]| {
        key.last()
            .is_some_and(|word| words.contains(&word.as_str()))
    };
    let longest = offered
        .chain(held)
        .filter(word)
        .max_by_key(|key| key.last().map(String::len));
    longest.unwrap_or_default().to_vec()
}

/// The bytes `problem` is shown at: its key's value, or what names its
/// table.
fn place(problem: &Problem, tables: &[Written]) -> Option<[usize; 2]> {
    let table = tables.iter().find(|one| one.section == problem.section)?;
    let held = table.keys.iter().find(|one| one.key == problem.key);
    held.map(|key| key.value)
        .or(table.name)
        .or(table.header)
        .filter(|_| !problem.section.is_empty())
}

#[cfg(test)]
mod tests;
