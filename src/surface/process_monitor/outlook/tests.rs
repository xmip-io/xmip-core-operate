use super::*;

#[test]
fn outlook_distinguishes_supported_finish_from_a_timer_or_message_wait() {
    let mut instance = WorkProcessInstance {
        state: "waiting".into(),
        expected_completion_unix_nanos: Some(200),
        until_unix_nanos: Some(100),
        ..WorkProcessInstance::default()
    };
    assert!(
        of(Some(1), 0, &[instance.clone()], 10)
            .0
            .contains("1 visible instance expected to finish around")
    );
    instance.expected_completion_unix_nanos = None;
    assert!(
        of(Some(1), 0, &[instance.clone()], 10)
            .0
            .starts_with("Next timer")
    );
    instance.until_unix_nanos = None;
    instance.waits_for = "message".into();
    assert_eq!(
        of(Some(1), 0, &[instance.clone()], 10).0,
        "Waiting for Messages; completion unknown"
    );
    assert_eq!(
        of(Some(1), 1, &[instance.clone()], 10).0,
        "Suspended; awaiting operator action"
    );
    instance.expected_completion_unix_nanos = Some(5);
    instance.waits_for.clear();
    assert_eq!(
        of(Some(1), 0, &[instance], 10).0,
        "No reliable completion estimate"
    );
    assert_eq!(of(Some(0), 0, &[], 10).0, "No active Work Processes");
    assert_eq!(of(None, 0, &[], 10).0, "No reliable completion estimate");
}

#[test]
fn the_forecast_shares_dates_and_collapses_times_in_the_same_second() {
    let waiting = |at| WorkProcessInstance {
        state: "waiting".into(),
        expected_completion_unix_nanos: Some(at),
        ..WorkProcessInstance::default()
    };
    let pair = [waiting(100), waiting(900_000_000)];
    assert_eq!(
        of(Some(78), 0, &pair, 0).0,
        "2 visible instances expected to finish around 1970-01-01 00:00:00 UTC"
    );
    assert_eq!(
        super::super::window(100, 1_000_000_000),
        "1970-01-01 00:00:00–00:00:01 UTC"
    );
    assert_eq!(
        super::super::window(100, 86_400_000_000_000),
        "1970-01-01 00:00:00 to 1970-01-02 00:00:00 UTC"
    );
}
