//! Completion outlooks from real current checkpoints, with explicit window coverage.

use observe::{WorkProcessInstance, WorkProcessInstances};
use std::collections::BTreeMap;

pub(super) fn instances(
    lists: &[&WorkProcessInstances],
    cluster: &str,
    name: &str,
) -> Vec<WorkProcessInstance> {
    let mut newest: BTreeMap<&str, &WorkProcessInstance> = BTreeMap::new();
    for list in lists.iter().filter(|list| {
        list.node.split("/node/").next() == Some(cluster)
            && list.work_process == name
            && list.kind == observe::work_process_instance::InstanceKind::WorkProcess
    }) {
        for instance in &list.instances {
            newest
                .entry(&instance.instance)
                .and_modify(|kept| {
                    if instance.updated_unix_nanos > kept.updated_unix_nanos {
                        *kept = instance;
                    }
                })
                .or_insert(instance);
        }
    }
    newest.into_values().cloned().collect()
}

pub(super) fn of(
    active: Option<u64>,
    suspended: u64,
    instances: &[WorkProcessInstance],
    now: i64,
) -> (String, String) {
    let explanation = "Expected times use the current executable's remaining-path model, \
        assuming the node and Storage are available and execution is not paused. \
        The first model supports only terminal timers with no further work. \
        Recent Instance windows are bounded; estimates do not cover unseen active Instances. \
        Historical mean minus age and the next timer alone are not completion models.";
    let said = if active == Some(0) {
        "No active Work Processes".to_string()
    } else if active.is_some_and(|count| count > 0 && count == suspended) {
        "Suspended; awaiting operator action".to_string()
    } else if active.is_some() {
        let current: Vec<_> = instances
            .iter()
            .filter(|instance| matches!(instance.state.as_str(), "running" | "waiting"))
            .collect();
        let expected: Vec<_> = current
            .iter()
            .filter_map(|instance| {
                instance
                    .expected_completion_unix_nanos
                    .filter(|at| *at > now)
            })
            .collect();
        if let (Some(first), Some(last)) = (expected.iter().min(), expected.iter().max()) {
            let range = super::window(*first, *last);
            let count = expected.len();
            let noun = if count == 1 { "instance" } else { "instances" };
            format!("{count} visible {noun} expected to finish around {range}")
        } else if let Some(next) = current
            .iter()
            .filter_map(|one| one.until_unix_nanos)
            .filter(|at| *at > now)
            .min()
        {
            format!("Next timer {}; completion unknown", super::stamped(next))
        } else if current.iter().any(|one| one.waits_for.contains("message")) {
            "Waiting for Messages; completion unknown".to_string()
        } else {
            "No reliable completion estimate".to_string()
        }
    } else {
        "No reliable completion estimate".to_string()
    };
    (said, explanation.to_string())
}

#[cfg(test)]
mod tests;
