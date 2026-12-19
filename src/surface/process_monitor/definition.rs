//! One configured Work Process: current population, history and completion outlook.

use super::english;
use super::{MonitorDefinition, MonitorHistory, covered, figure, stamped};
use observe::WorkProcessInstances;

pub(super) fn of(list: &WorkProcessInstances) -> MonitorDefinition {
    let life = list.lifecycle.as_ref();
    let active = life.filter(|life| life.complete).map(|life| life.active);
    let standing = life.filter(|life| life.complete).map_or_else(
        || "Full population not available".to_string(),
        |life| super::standing(life.running, life.waiting, life.suspended),
    );
    let histories =
        life.map_or_else(Vec::new, |life| {
            life.history
            .iter()
            .map(|period| {
                let bounds = if period.period == "all" { period.label.clone() }
                    else { format!("{} to {}", stamped(period.from_unix_nanos),
                        stamped(period.to_unix_nanos)) };
                MonitorHistory {
                    period: period.period.clone(),
                    completed: figure(Some(period.completed), !covered(life, period)),
                    mean: duration(period.mean_nanos),
                    range: if period.timed > 0 {
                        format!(
                            "{}–{}",
                            duration(period.shortest_nanos),
                            duration(period.longest_nanos)
                        )
                    } else {
                        "Unavailable".to_string()
                    },
                    title: format!(
                        "{}; {} timed completions. Elapsed duration includes waits. \
                Historical values describe this configured Work Process; versions and \
                paths have not been proven comparable for prediction. \
                Period: {}. {}",
                        period.label,
                        period.timed,
                        bounds,
                        if life.history_complete {
                            "Full completion history."
                        } else {
                            "Capture coverage starts with this feature; older already-cleaned-up \
                             completion history cannot be recovered."
                        }
                    ),
                }
            })
            .collect()
        });
    let (outlook, outlook_title) = super::outlook::of(
        active,
        life.map_or(0, |life| life.suspended),
        &list.instances,
        observe::now_unix_nanos(),
    );
    MonitorDefinition {
        name: list.work_process.clone(),
        active: active.map_or_else(
            || "Unavailable".to_string(),
            |count| english::figure(Some(count)),
        ),
        standing,
        title: life.map_or_else(
            || "Lifecycle facts not published".to_string(),
            |life| {
                format!(
                    "Observed at {}. Capture started {}. {}",
                    stamped(life.observed_unix_nanos),
                    stamped(life.since_unix_nanos),
                    if life.complete {
                        "Full population."
                    } else {
                        "Legacy coverage is incomplete."
                    }
                )
            },
        ),
        outlook,
        outlook_title,
        history: histories,
    }
}

fn duration(nanos: Option<u64>) -> String {
    nanos.map_or_else(
        || "Unavailable".to_string(),
        |nanos| {
            if nanos < 1_000_000 {
                "<1 ms".to_string()
            } else if nanos < 1_000_000_000 {
                format!("{} ms", nanos / 1_000_000)
            } else {
                english::lasted(nanos)
            }
        },
    )
}
