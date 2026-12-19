//! Work Process lifecycle presentation, shared by every Operations surface.
//! Replica populations are alternatives, never numbers to add together.

mod definition;
mod outlook;

use std::collections::BTreeMap;

use observe::WorkProcessInstances;
use observe::process_lifecycle::{CompletionPeriod, ProcessLifecycle};
use observe::work_process_instance::InstanceKind;
use serde::Serialize;

use super::english;

/// A count card and a historical view, with no implicit history-period default.
#[derive(Clone, Debug, Default, PartialEq, Eq, Serialize)]
pub struct ProcessMonitor {
    pub labels: MonitorLabels,
    pub active: String,
    pub active_title: String,
    pub standing: Option<String>,
    pub periods: Vec<MonitorPeriod>,
    pub definitions: Vec<MonitorDefinition>,
}

/// Native UI resources; bindings and markup do not keep another word table.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize)]
pub struct MonitorLabels {
    pub heading: &'static str,
    pub description: &'static str,
    pub history: &'static str,
    pub choose: &'static str,
    pub period_title: &'static str,
    pub empty: &'static str,
    pub active: &'static str,
    pub completed: &'static str,
    pub mean: &'static str,
    pub range: &'static str,
}

impl MonitorLabels {
    const ENGLISH: Self = Self {
        heading: "Work Processes",
        description: "Work Process history and completion outlook",
        history: "Completion history",
        choose: "Choose history period…",
        period_title: "Choose the historical period for completed counts; \
            active counts include unfinished Instances of any age",
        empty: "No Work Process lifecycle facts have been published for this configuration. \
            Check its configured Work Processes and runtime connection.",
        active: "active",
        completed: "completed",
        mean: "recorded mean",
        range: "range",
    };
}

#[derive(Clone, Debug, Default, PartialEq, Eq, Serialize)]
pub struct MonitorPeriod {
    pub period: String,
    pub label: String,
    pub completed: String,
    pub title: String,
}

#[derive(Clone, Debug, Default, PartialEq, Eq, Serialize)]
pub struct MonitorDefinition {
    pub name: String,
    pub active: String,
    pub standing: String,
    pub title: String,
    pub outlook: String,
    pub outlook_title: String,
    pub history: Vec<MonitorHistory>,
}

#[derive(Clone, Debug, Default, PartialEq, Eq, Serialize)]
pub struct MonitorHistory {
    pub period: String,
    pub completed: String,
    pub mean: String,
    pub range: String,
    pub title: String,
}

impl ProcessMonitor {
    /// Combine execution windows with independent Storage-backed observations.
    #[must_use]
    pub fn with_populations(
        lists: &[&WorkProcessInstances],
        populations: &[observe::process_lifecycle::ProcessPopulation],
    ) -> Self {
        let mut chosen = BTreeMap::new();
        for population in populations.iter().filter(|population| {
            population.node.split("/node/").next() == Some(population.cluster.as_str())
        }) {
            let key = (
                population.cluster.as_str(),
                population.work_process.as_str(),
            );
            let stamp = |one: &observe::process_lifecycle::ProcessPopulation| {
                one.lifecycle.as_ref().map(|life| life.observed_unix_nanos)
            };
            chosen
                .entry(key)
                .and_modify(
                    |kept: &mut &observe::process_lifecycle::ProcessPopulation| {
                        if stamp(population) > stamp(kept) {
                            *kept = population;
                        }
                    },
                )
                .or_insert(population);
        }
        let observed: Vec<_> = chosen
            .values()
            .map(|population| WorkProcessInstances {
                node: population.node.clone(),
                work_process: population.work_process.clone(),
                lifecycle: population.lifecycle.clone(),
                instances: outlook::instances(lists, &population.cluster, &population.work_process),
                ..WorkProcessInstances::default()
            })
            .collect();
        let all: Vec<_> = lists
            .iter()
            .copied()
            .filter(|list| {
                let root = list.node.split("/node/").next().unwrap_or(&list.node);
                !chosen.contains_key(&(root, list.work_process.as_str()))
            })
            .chain(observed.iter())
            .collect();
        Self::of(&all)
    }
    /// One population per configured definition, using its most recent replica.
    /// Missing and incomplete publications stay unknown; recent rows are not totals.
    #[must_use]
    pub fn of(lists: &[&WorkProcessInstances]) -> Self {
        let mut definitions: BTreeMap<(&str, &str), &WorkProcessInstances> = BTreeMap::new();
        for list in lists
            .iter()
            .filter(|list| list.kind == InstanceKind::WorkProcess)
        {
            let cluster = list.node.split("/node/").next().unwrap_or(&list.node);
            definitions
                .entry((cluster, &list.work_process))
                .and_modify(|kept| {
                    let stamp = |list: &WorkProcessInstances| {
                        list.lifecycle
                            .as_ref()
                            .map_or(i64::MIN, |life| life.observed_unix_nanos)
                    };
                    if stamp(list) > stamp(kept) {
                        *kept = list;
                    }
                })
                .or_insert(list);
        }
        let populations: Vec<Option<&ProcessLifecycle>> = definitions
            .values()
            .map(|list| list.lifecycle.as_ref())
            .collect();
        let sum = |read: fn(&ProcessLifecycle) -> u64| {
            populations.iter().try_fold(0_u64, |count, one| {
                let life = one.filter(|life| life.complete)?;
                count.checked_add(read(life))
            })
        };
        let active = sum(|life| life.active).filter(|_| !populations.is_empty());
        let standing = active.and_then(|_| {
            Some(standing(
                sum(|life| life.running)?,
                sum(|life| life.waiting)?,
                sum(|life| life.suspended)?,
            ))
        });
        let periods = observe::process_lifecycle::HISTORY_PERIODS
            .into_iter()
            .map(|(key, label, _)| {
                let partial = populations
                    .iter()
                    .flatten()
                    .any(|life| history(life, key).is_some_and(|period| !covered(life, period)));
                let completed = total(
                    populations.iter().map(|life| {
                        life.and_then(|life| history(life, key))
                            .map(|period| period.completed)
                    }),
                    !populations.is_empty(),
                    partial,
                );
                MonitorPeriod {
                    period: key.to_string(),
                    label: label.to_string(),
                    completed,
                    title: "Completed Work Process instances in the selected history period; \
                    durable completion history survives detailed Instance cleanup. \
                    'At least' means the period includes time before complete capture; \
                    missing publications are unavailable, never zero."
                        .to_string(),
                }
            })
            .collect();
        Self {
            labels: MonitorLabels::ENGLISH,
            active: figure(active, false),
            standing,
            active_title: "Unfinished Work Process instances, including waits and suspended \
                instances; replicas counted once. Full-population lifecycle totals, \
                independent of the recent Instance list."
                .to_string(),
            periods,
            definitions: definitions
                .values()
                .map(|list| definition::of(list))
                .collect(),
        }
    }
}

fn standing(running: u64, waiting: u64, suspended: u64) -> String {
    let count = |value| english::figure(Some(value));
    format!(
        "{} running · {} waiting · {} suspended",
        count(running),
        count(waiting),
        count(suspended)
    )
}

fn total(mut values: impl Iterator<Item = Option<u64>>, any: bool, partial: bool) -> String {
    let count = values.try_fold(0_u64, |sum, one| sum.checked_add(one?));
    if any {
        figure(count, partial)
    } else {
        "Unavailable".to_string()
    }
}

fn history<'a>(life: &'a ProcessLifecycle, key: &str) -> Option<&'a CompletionPeriod> {
    life.history.iter().find(|period| period.period == key)
}

fn covered(life: &ProcessLifecycle, period: &CompletionPeriod) -> bool {
    life.history_complete
        || period.period == "all"
        || period.from_unix_nanos >= life.since_unix_nanos
}

fn figure(count: Option<u64>, partial: bool) -> String {
    count.map_or_else(
        || "Unavailable".to_string(),
        |count| {
            let value = english::figure(Some(count));
            if partial {
                format!("At least {value}")
            } else {
                value
            }
        },
    )
}

fn stamped(nanos: i64) -> String {
    window(nanos, nanos)
}

/// Compare the times at display precision. Different checkpoints can share a second.
fn window(first: i64, last: i64) -> String {
    let parts = |nanos| {
        let t = codec::civil::CivilTime::from_unix_nanos(i128::from(nanos));
        (
            format!("{:04}-{:02}-{:02}", t.year, t.month, t.day),
            format!("{:02}:{:02}:{:02}", t.hour, t.minute, t.second),
        )
    };
    let (date, start) = parts(first);
    let (end_date, end) = parts(last);
    if date != end_date {
        format!("{date} {start} to {end_date} {end} UTC")
    } else if start != end {
        format!("{date} {start}–{end} UTC")
    } else {
        format!("{date} {start} UTC")
    }
}

#[cfg(test)]
mod tests;
