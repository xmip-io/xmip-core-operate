//! `xmip_operate.h` section 29, a Work Process's Instances: listed from the
//! Ledger or as a read publication carries them, forwarded (ADR-0066,
//! amendment 2026-11-25). A Resume or a Dismiss of a Message that failed at
//! a Work Process reaches a node through its operate listener's door and
//! Xmip Storage, as section 16's acts do, never here.
//!
//! The list is `runtime::work_step`'s. This writes one list's JSON, once,
//! for this process's nodes and for a read publication alike.
#![expect(
    unsafe_code,
    reason = "each export reads what a surface handed over and writes the list where it was told"
)]

#[cfg(feature = "node")]
use abi::ffi::Str;
use abi::ffi::status;
use abi::operate::publication::Publication as Handle;
#[cfg(feature = "node")]
use node::Scope;
use observe::{WorkProcessInstance, WorkProcessInstances};
use serde_json::{Value, json};

#[cfg(feature = "node")]
use crate::Refusal;
use crate::ffi::publication::Read;
use crate::ffi::rule::refuse;
use crate::ffi::text::{object, with_held};
#[cfg(feature = "node")]
use crate::ffi::text::{tell, texts};
use crate::surface::english;
use crate::surface::instance_heading::InstanceHeading;
use crate::surface::instance_query::duration_nanos;
#[cfg(feature = "node")]
use runtime::work_step::WorkStep;

/// One Instance of `list` as the header writes it, headed as every surface
/// heads it, how long it ran counted to `now` where it still runs.
fn instance(list: &WorkProcessInstances, one: &WorkProcessInstance, now: i64) -> Value {
    let heading = InstanceHeading::work_process(list, one);
    let ran = duration_nanos(one, now);
    json!({
        "instance": one.instance,
        "heading": heading.shown,
        "heading_title": heading.title,
        "state": one.state,
        "waits_for": one.waits_for,
        "until_unix_nanos": one.until_unix_nanos,
        "correlations": one.correlations,
        "code": one.code,
        "reason": one.reason,
        "failed_by": one.failed_by,
        "values": one.values,
        "history": one.history,
        "earlier": one.earlier,
        "turns": one.turns,
        "updated_unix_nanos": one.updated_unix_nanos,
        "started_unix_nanos": one.started_unix_nanos,
        "stopped_unix_nanos": one.stopped_unix_nanos,
        "duration_nanos": ran,
        "duration": english::lasted(ran),
    })
}

/// A list of each Work Process's Instances as the header writes it.
pub(crate) fn listed<'a>(lists: impl Iterator<Item = &'a WorkProcessInstances>) -> String {
    let now = observe::now_unix_nanos();
    let written = |list: &WorkProcessInstances| {
        let instances = list.instances.iter().map(|one| instance(list, one, now));
        object([
            ("node", json!(list.node)),
            ("work_process", json!(list.work_process)),
            ("failed_count", json!(list.failed_count)),
            ("failed", json!(list.failed)),
            ("instances", instances.collect()),
        ])
    };
    object([("work_process_instances", lists.map(written).collect())]).to_string()
}

/// The Instances of `work_process` (empty: every one) of every node in this
/// process at or beneath `node` (empty: all), read from the Ledger, at most
/// `most` of each (0: `work_step::INSTANCE_PAGE`, a hundred), as
/// `runtime::work_step::WorkStep::instances` reads them; `XMIP_E_IO` with
/// why where the Ledger did not answer.
///
/// # Safety
/// `node` and `work_process` point at their stated length of readable
/// bytes; `out` has room for `cap` bytes; `out_len` is writable.
#[unsafe(no_mangle)]
#[cfg(feature = "node")]
pub unsafe extern "C" fn xmip_instances_v1(
    node: Str,
    work_process: Str,
    most: u32,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        let strings = [node, work_process];
        // SAFETY: the caller upholds the header's contract on both strings.
        let Some([node, work_process]) = (unsafe { texts(&strings) }) else {
            return status::MALFORMED;
        };
        let said = instances(node, work_process, most).map(|lists| listed(lists.iter()));

        // SAFETY: `out` and `out_len` per the contract.
        unsafe { tell(said, out, cap, out_len) }
    })
}

/// Each Work Process's Instances, as [`xmip_instances_v1`] lists them, or
/// [`Refusal::Io`] with why the Ledger did not answer.
#[cfg(feature = "node")]
fn instances(
    node: &str,
    work_process: &str,
    most: u32,
) -> Result<Vec<WorkProcessInstances>, Refusal> {
    let within = Scope::new(node);
    let mut lists = Vec::new();
    for step in WorkStep::registered() {
        if !within.contains(Scope::new(step.node())) {
            continue;
        }
        let names: Vec<String> = step
            .running()
            .iter()
            .map(|running| running.name.clone())
            .filter(|name| work_process.is_empty() || name == work_process)
            .collect();
        for name in names {
            lists.push(step.instances(&name, most).map_err(Refusal::io_said)?);
        }
    }
    Ok(lists)
}

/// What a read publication carries of Work Processes' Instances.
///
/// # Safety
/// `publication` is a live handle; `out` has room for `cap` bytes;
/// `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_publication_instances_v1(
    publication: *const Handle,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    let carried = |read: &Read| {
        let text = listed(read.publication.work_process_instances.iter());
        // SAFETY: `out` and `out_len` per the contract above.
        unsafe { refuse(&text, out, cap, out_len) };
        status::OK
    };
    // SAFETY: `publication` is a live handle per the contract above.
    abi::guarded(status::PANIC, || unsafe {
        with_held(publication, status::INVALID, carried)
    })
}

#[cfg(all(test, feature = "node"))]
mod tests {
    use super::*;
    use crate::ffi::text::borrow;

    #[test]
    fn the_exports_have_the_shapes_the_binding_declares() {
        let _: abi::operate::instance::InstancesFn = xmip_instances_v1;
        let _: abi::operate::instance::PublicationInstancesFn = xmip_publication_instances_v1;
    }

    #[test]
    fn no_node_here_lists_no_instances_and_a_list_has_the_headers_shape() {
        let node = format!(
            "{}-ffi-instances",
            configure::fixture::test_cluster().node_scope(0)
        );
        let mut buffer = vec![0u8; 1024];
        let mut length = 0usize;
        // SAFETY: every pointer is this test's own, alive for the call.
        let code = unsafe {
            xmip_instances_v1(
                borrow(&node),
                borrow(""),
                0,
                buffer.as_mut_ptr(),
                buffer.len(),
                &raw mut length,
            )
        };
        assert_eq!(code, status::OK);
        let said: Value =
            serde_json::from_slice(&buffer[..length]).expect("the Instances should be JSON");
        assert_eq!(said["work_process_instances"], json!([]));

        let list = WorkProcessInstances {
            node,
            work_process: "Order in parts".to_string(),
            instances: vec![WorkProcessInstance {
                instance: "i".to_string(),
                state: "waiting".to_string(),
                waits_for: "message or time".to_string(),
                until_unix_nanos: Some(9),
                correlations: vec![["Order".to_string(), "A-1001".to_string()]],
                values: vec![["Delivered".to_string(), "2".to_string()]],
                turns: 3,
                started_unix_nanos: 4,
                stopped_unix_nanos: Some(9),
                ..WorkProcessInstance::default()
            }],
            failed_count: 1,
            failed: vec![observe::FailedMessage {
                journey: "j".to_string(),
                sequence: 4,
                reason: "threw offline".to_string(),
            }],
        };
        let read: Value = serde_json::from_str(&listed(std::iter::once(&list)))
            .expect("a list of Instances should be JSON");
        let first = &read["work_process_instances"][0];
        assert_eq!(first["work_process"], "Order in parts");
        assert_eq!(first["failed_count"], 1);
        assert_eq!(first["failed"][0]["journey"], "j");
        let one = &first["instances"][0];
        let heading = InstanceHeading::work_process(&list, &list.instances[0]);
        assert_eq!(one["heading"], "Work Process Order in parts · i");
        assert_eq!(one["heading_title"], heading.title.as_str());
        assert_eq!(one["state"], "waiting");
        assert_eq!(one["until_unix_nanos"], 9);
        assert_eq!(one["correlations"][0], json!(["Order", "A-1001"]));
        assert_eq!(one["values"][0], json!(["Delivered", "2"]));
        assert_eq!(
            (
                &one["started_unix_nanos"],
                &one["stopped_unix_nanos"],
                &one["duration_nanos"]
            ),
            (&json!(4), &json!(9), &json!(5)),
            "when it started and stopped, and how long it ran"
        );
        assert_eq!(one["duration"], "0s", "in a person's words");
        assert_eq!(
            read.get("orders"),
            None,
            "a snapshot is read, never acted on"
        );
    }
}
