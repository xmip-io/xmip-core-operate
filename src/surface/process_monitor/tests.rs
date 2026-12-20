use super::*;

#[test]
fn storage_sources_survive_a_host_outage_are_scoped_and_do_not_duplicate_replicas() {
    use observe::process_lifecycle::ProcessPopulation;
    let fixture = configure::fixture::test_cluster();
    let execution = list("worker", 10, 4);
    let primary = ProcessPopulation {
        node: fixture.node_scope(0),
        cluster: fixture.scope(),
        work_process: "Orders".to_string(),
        lifecycle: list("unused", 20, 7).lifecycle,
    };
    let mut standby = primary.clone();
    standby.node = fixture.node_scope(1);
    standby.lifecycle = None;
    let facts = [primary.clone(), standby.clone()];
    let from_store = ProcessMonitor::with_populations(&[], &facts);
    assert_eq!(from_store.active, "7");
    assert_eq!(from_store.periods[0].completed, "42");
    assert_eq!(from_store.definitions.len(), 1);
    assert_eq!(
        ProcessMonitor::with_populations(&[&execution], &facts),
        from_store
    );
    assert_eq!(
        ProcessMonitor::with_populations(&[&execution], &[standby]).active,
        "Unavailable",
        "failed Storage cannot reuse stale host facts"
    );
    let mut foreign = primary;
    foreign.cluster = format!("xmip:///{}", fixture.other());
    assert_eq!(
        ProcessMonitor::with_populations(&[], &[foreign]).active,
        "Unavailable"
    );
}

fn list(node: &str, observed: i64, active: u64) -> WorkProcessInstances {
    WorkProcessInstances {
        node: format!("{}/node/{node}", configure::fixture::test_cluster().scope()),
        work_process: "Orders".to_string(),
        lifecycle: Some(ProcessLifecycle {
            definition: "configured definition".to_string(),
            observed_unix_nanos: observed,
            complete: true,
            history_complete: true,
            active,
            waiting: active,
            history: vec![CompletionPeriod {
                period: "all".to_string(),
                label: "All captured history".to_string(),
                completed: 42,
                timed: 40,
                mean_nanos: Some(5_000_000),
                shortest_nanos: Some(1_000_000),
                longest_nanos: Some(90_000_000),
                ..CompletionPeriod::default()
            }],
            ..ProcessLifecycle::default()
        }),
        ..WorkProcessInstances::default()
    }
}

#[test]
fn replicas_are_not_added_and_the_recent_window_is_not_a_population() {
    let old = list("a", 10, 4);
    let new = list("b", 20, 7);
    assert_eq!(new.instances, []);
    let monitor = ProcessMonitor::of(&[&old, &new]);
    assert_eq!(monitor.active, "7");
    assert_eq!(monitor.periods[0].completed, "42");
    assert_eq!(monitor.definitions.len(), 1);
    assert_eq!(monitor.definitions[0].history[0].mean, "5 ms");
    assert_eq!(monitor.definitions[0].history[0].range, "1 ms–90 ms");
    assert_eq!(
        monitor.definitions[0].outlook,
        "No reliable completion estimate"
    );
}

#[test]
fn missing_legacy_and_other_kinds_do_not_become_known_zeroes() {
    let mut unknown = list("a", 10, 4);
    unknown.lifecycle.as_mut().expect("life").complete = false;
    unknown.lifecycle.as_mut().expect("life").history_complete = false;
    let mut receive = list("b", 20, 999);
    receive.kind = InstanceKind::ReceiveLocation;
    let monitor = ProcessMonitor::of(&[&unknown, &receive]);
    assert_eq!(monitor.active, "Unavailable");
    assert_eq!(
        monitor.periods[0].completed, "42",
        "all captured is explicitly scoped"
    );
    assert_eq!(monitor.definitions.len(), 1);
    unknown.lifecycle = None;
    assert_eq!(ProcessMonitor::of(&[&unknown]).active, "Unavailable");
    assert_eq!(ProcessMonitor::of(&[]).active, "Unavailable");
}

#[test]
fn a_different_configured_definition_is_added_and_an_empty_population_needs_no_eta() {
    let first = list("a", 10, 4);
    let mut second = list("b", 20, 0);
    second.work_process = "Invoices".to_string();
    let monitor = ProcessMonitor::of(&[&first, &second]);
    assert_eq!(monitor.active, "4");
    assert_eq!(monitor.periods[0].completed, "84");
    assert_eq!(monitor.definitions[0].outlook, "No active Work Processes");
}

#[test]
fn historical_periods_predating_capture_are_explicit_lower_bounds() {
    let mut list = list("a", 20, 7);
    let life = list.lifecycle.as_mut().expect("life");
    life.history_complete = false;
    life.since_unix_nanos = 10;
    life.history.push(CompletionPeriod {
        period: "today".to_string(),
        from_unix_nanos: 0,
        to_unix_nanos: 20,
        completed: 8,
        ..CompletionPeriod::default()
    });
    let monitor = ProcessMonitor::of(&[&list]);
    assert_eq!(
        monitor.periods[0].completed, "42",
        "all captured is exact within its stated scope"
    );
    assert_eq!(monitor.periods[1].completed, "At least 8");
    assert_eq!(monitor.definitions[0].history[1].completed, "At least 8");
    list.lifecycle.as_mut().expect("life").since_unix_nanos = 0;
    assert_eq!(ProcessMonitor::of(&[&list]).periods[1].completed, "8");
}

#[test]
fn the_card_combines_states_across_definitions_once_and_requires_complete_counts() {
    let stale = list("old", 1, 100);
    let orders = list("worker", 10, 4);
    let mut returns = list("worker", 10, 3);
    returns.work_process = "Returns".into();
    let life = returns.lifecycle.as_mut().expect("life");
    life.running = 2;
    life.waiting = 0;
    life.suspended = 1;
    let card = ProcessMonitor::of(&[&stale, &orders, &returns]);
    assert_eq!(card.active, "7");
    assert_eq!(card.periods[0].completed, "84");
    assert_eq!(
        card.standing.as_deref(),
        Some("2 running · 4 waiting · 1 suspended")
    );
    returns.lifecycle = None;
    let partial = ProcessMonitor::of(&[&orders, &returns]);
    assert_eq!(partial.active, "Unavailable");
    assert_eq!(partial.standing, None);
    assert_eq!(partial.periods[0].completed, "Unavailable");
}
