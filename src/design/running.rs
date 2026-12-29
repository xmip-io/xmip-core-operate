//! Where the work of a cluster's file runs, as a designer shows it node by
//! node, and the edit that moves a piece of it to another node.
//!
//! Which node runs what is configure's (`placed::running::runs`): the nodes
//! the bindings name, or the one placement where no binding names any. Here
//! an unfinished file is read too — a binding naming no node yet runs
//! nowhere yet — and a move is written as the bindings say it. A file that
//! left every node to the placement leaves none to it once one binding names
//! its node, so the first move writes what the placement gave the others.

use configure::cluster::{self, NODES};
use configure::placed::running;
use configure::placed::{Placed, Placement};
use configure::section::SECTIONS;
use observe::topology::layout::layout;
use observe::topology::{NodeKind, Origin, Topology, TopologyNode};
use serde::Serialize;
use toml_edit::{ArrayOfTables, Item, Table, value};

use super::entry::{add_entry, named, walk};
use crate::Refusal;
use crate::wire::{wire_band, wire_column};

/// The list of the bindings, each naming the Application it binds.
const BINDINGS: &str = "applications";
const NAME: &str = "name";
const NODE: &str = "node";
/// The lists of an Application whose entries run on nodes.
const PLACED: [Placed; 3] = [Placed::Receive, Placed::Send, Placed::Process];

/// Where the work of one file runs.
#[derive(Clone, Debug, Default, PartialEq, Eq, Serialize)]
pub struct Runs {
    /// The nodes, in the order the Topology stands them.
    pub nodes: Vec<Stands>,
    pub work: Vec<Work>,
    pub refused: Vec<Refused>,
    /// The work bound to a node that does not serve it.
    pub unfit: Vec<Refused>,
    /// Whether the file's bindings name the nodes; placed where they do not.
    pub bound: bool,
}

/// One node, and where the Topology stands it by its roles
/// ([`observe::topology::layout`]): the band from the top and the column
/// from the left, as `xmip_operate.h` numbers them.
#[derive(Clone, Debug, PartialEq, Eq, Serialize)]
pub struct Stands {
    pub node: String,
    pub roles: String,
    pub band: i32,
    pub column: i32,
}

/// One piece of work, by its table in its Application's design.
#[derive(Clone, Debug, PartialEq, Eq, Serialize)]
pub struct Work {
    pub section: Vec<String>,
    pub nodes: Vec<String>,
}

/// Why the node does not take the work `sections` name, every piece where
/// none.
#[derive(Clone, Debug, PartialEq, Eq, Serialize)]
pub struct Refused {
    pub said: String,
    pub sections: Vec<Vec<String>>,
}

/// Where the work of `cluster` runs. A file the placement cannot read says
/// so in `refused`: no node takes anything yet.
///
/// # Errors
/// The text is not TOML.
pub fn runs(cluster: &str) -> Result<Runs, Refusal> {
    let mut file: toml::Table = toml::from_str(cluster)
        .map_err(|error| Refusal::Malformed(format!("{}: {error}", configure::PARSE_FAILED)))?;
    let nodes = stands(cluster, &file);
    settled(&mut file);
    let read = file.to_string();
    let found = running::runs(&read).and_then(|found| {
        let unfit = running::unfit(&read, &found)?;
        Ok((found, unfit))
    });
    let (found, unfit) = match found {
        Ok(found) => found,
        Err(said) => {
            return Ok(Runs {
                nodes,
                refused: vec![Refused {
                    said,
                    sections: Vec::new(),
                }],
                ..Runs::default()
            });
        }
    };
    let mut work: Vec<Work> = Vec::new();
    for Placement {
        placed,
        application,
        name,
        node,
        ..
    } in found.running.into_iter().map(|one| one.placement)
    {
        let section = designed(placed, &application, &name);
        match work.iter_mut().find(|one| one.section == section) {
            Some(one) if one.nodes.contains(&node) => {}
            Some(one) => one.nodes.push(node),
            None => work.push(Work {
                section,
                nodes: vec![node],
            }),
        }
    }
    let refused = |every: configure::placed::refused::Refused| -> Vec<Refused> {
        let said = every.into_iter().map(|(said, untaken)| Refused {
            said,
            sections: untaken
                .iter()
                .map(|one| designed(one.placed, &one.application, &one.name))
                .collect(),
        });
        said.collect()
    };
    Ok(Runs {
        nodes,
        work,
        refused: refused(found.refused),
        unfit: refused(unfit),
        bound: found.bound,
    })
}

/// Every node `cluster`, read as `file`, declares, where the Topology
/// stands it; a role it does not know stands a node with those of none.
fn stands(cluster: &str, file: &toml::Table) -> Vec<Stands> {
    let places = cluster::storage_places(cluster).unwrap_or_default();
    let declared = file.get(NODES).and_then(toml::Value::as_table);
    let nodes = declared.into_iter().flatten();
    let nodes: Vec<TopologyNode> = nodes
        .map(|(name, node)| TopologyNode {
            id: name.clone(),
            parent: String::new(),
            label: name.clone(),
            kind: NodeKind::Node,
            scope: name.clone(),
            state: observe::Health::Fine,
            origin: Origin::Configured,
            load: 0.0,
            activity: 0.0,
            evidence: String::new(),
            roles: node
                .get(cluster::ROLES)
                .and_then(toml::Value::as_str)
                .unwrap_or_default()
                .to_string(),
            place: places
                .iter()
                .find(|(node, _)| node == name)
                .map(|(_, place)| *place),
            standing: None,
        })
        .collect();
    let drawn = Topology {
        nodes,
        ..Topology::default()
    };
    let mut places = layout(&drawn, "", &[]);
    places.sort_by(|one, other| {
        let of = (one.band, one.column).cmp(&(other.band, other.column));
        of.then(one.y.total_cmp(&other.y))
            .then(one.x.total_cmp(&other.x))
    });
    let at = |place: &observe::topology::layout::Place| Stands {
        node: place.id.clone(),
        roles: drawn
            .nodes
            .iter()
            .find(|node| node.id == place.id)
            .map_or_default(|node| node.roles.clone()),
        band: wire_band(place.band),
        column: wire_column(place.column),
    };
    places.iter().map(at).collect()
}

/// The table designing the work `name` of `application`.
fn designed(placed: Placed, application: &str, name: &str) -> Vec<String> {
    [SECTIONS, application, placed.list(), name]
        .map(str::to_string)
        .to_vec()
}

/// Leave of `file`'s bindings what names both its work and its node, and is
/// bound: where an unfinished one runs is not said yet.
fn settled(file: &mut toml::Table) {
    let said = |entry: &toml::Value, key: &str| {
        let text = entry.get(key).and_then(toml::Value::as_str);
        text.is_some_and(|text| !text.trim().is_empty())
    };
    let Some(toml::Value::Array(bindings)) = file.get_mut(BINDINGS) else {
        return;
    };
    bindings.retain(|binding| said(binding, NAME));
    for binding in bindings.iter_mut().filter_map(toml::Value::as_table_mut) {
        for list in PLACED.map(Placed::list) {
            let Some(toml::Value::Array(entries)) = binding.get_mut(list) else {
                continue;
            };
            entries.retain(|entry| said(entry, NAME) && said(entry, NODE));
            // What it is bound as besides its node says nothing of where.
            for entry in entries.iter_mut().filter_map(toml::Value::as_table_mut) {
                entry.retain(|key, _| [NAME, NODE].contains(&key));
                if list != Placed::Process.list() {
                    entry.insert("address".to_string(), String::new().into());
                }
            }
        }
    }
}

/// Bind the work designed at `section` of `source`, read as `root`, to the
/// node `to` instead of the node `from`: to one more where `from` is none,
/// and to none where `to` is.
///
/// # Errors
/// `section` is no Receive Location, Send Port or Work Process of the
/// design, or `to` no node of it.
pub(super) fn run(
    root: &mut Table,
    source: &str,
    section: &[String],
    from: Option<&str>,
    to: Option<&str>,
) -> Result<(), Refusal> {
    let [sections, application, list, name] = section else {
        return Err("a node runs a Receive Location, a Send Port or a Work Process".into());
    };
    let placed = PLACED.into_iter().find(|one| one.list() == list);
    let placed = placed
        .filter(|_| sections == SECTIONS)
        .ok_or("a node runs a Receive Location, a Send Port or a Work Process")?;
    walk(root, section, false)?;
    if let Some(to) = to {
        let nodes = cluster::nodes(source)?;
        if !nodes.iter().any(|node| node == to) {
            return Err(Refusal::NotFound(format!(
                "the cluster declares no node '{to}'"
            )));
        }
    }
    let found = runs(source)?;
    if !found.bound {
        for work in &found.work {
            let [_, application, list, name] = &work.section[..] else {
                continue;
            };
            for node in &work.nodes {
                let entries = bindings(root, application, list)?;
                bind(entries, list, name, None, Some(node));
            }
        }
    }
    let entries = bindings(root, application, placed.list())?;
    bind(entries, list, name, from, to);
    let empty = entries.is_empty();
    if empty {
        walk(root, &[BINDINGS.into(), application.clone()], false)?.remove(list);
    }
    Ok(())
}

/// The list `list` of the binding of `application` in `root`, begun where
/// there is none.
fn bindings<'t>(
    root: &'t mut Table,
    application: &str,
    list: &str,
) -> Result<&'t mut ArrayOfTables, Refusal> {
    let at = [BINDINGS.to_string(), application.to_string()];
    if walk(root, &at, false).is_err() {
        add_entry(root, &at[..1], application)?;
    }
    walk(root, &at, false)?
        .entry(list)
        .or_insert_with(|| Item::ArrayOfTables(ArrayOfTables::new()))
        .as_array_of_tables_mut()
        .ok_or_else(|| format!("{list} is written inline; the designer edits it as tables").into())
}

/// Say in `entries` that the work `name` runs on `to` instead of `from`. A
/// Work Process has an entry for each of its nodes; anything else has one,
/// which keeps what else it says.
fn bind(entries: &mut ArrayOfTables, list: &str, name: &str, from: Option<&str>, to: Option<&str>) {
    let each_node = list == Placed::Process.list();
    let on = |entry: &Table, node: Option<&str>| {
        named(entry) == name && entry.get(NODE).and_then(Item::as_str) == node
    };
    if each_node && to.is_some() && entries.iter().any(|entry| on(entry, to)) {
        if from.is_some() && from != to {
            entries.retain(|entry| !on(entry, from));
        }
        return;
    }
    if each_node && to.is_none() {
        entries.retain(|entry| !on(entry, from));
        return;
    }
    let held = entries
        .iter_mut()
        .find(|entry| named(entry) == name && (!each_node || on(entry, from) || on(entry, None)));
    match (held, to) {
        (Some(entry), Some(to)) => match entry.get_mut(NODE).and_then(Item::as_value_mut) {
            Some(node) => {
                let kept = std::mem::take(node.decor_mut());
                *node = to.into();
                *node.decor_mut() = kept;
            }
            None => entry[NODE] = value(to),
        },
        (Some(entry), None) => {
            entry.remove(NODE);
        }
        (None, None) => {}
        (None, Some(to)) => {
            let mut entry = Table::new();
            entry.decor_mut().set_prefix("\n");
            entry[NAME] = value(name);
            entry[NODE] = value(to);
            if !each_node {
                entry["start"] = value(true);
            }
            entries.push(entry);
        }
    }
}

#[cfg(test)]
mod tests;
