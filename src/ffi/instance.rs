//! `xmip_operate.h` section 29, the Instances of a Work Process, a Receive
//! Location and a Send Location: listed from the Ledger or as a read
//! publication carries them, forwarded (ADR-0066, amendments 2026-11-25 and
//! 2026-12-09). A Resume or a Dismiss of a Message that failed at a Work
//! Process reaches a node through its operate listener's door and Xmip
//! Storage, as section 16's acts do, never here.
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
use crate::surface::instance_path::{InstancePath, said};
use crate::surface::instance_query::duration_nanos;
use crate::surface::instance_uri::{self, InstanceUri, kind_name};
#[cfg(feature = "node")]
use runtime::work_step::WorkStep;

/// A URI's steps as the header writes them, top first.
fn steps(uri: &InstanceUri) -> Vec<Value> {
    uri.steps
        .iter()
        .map(|step| {
            json!({
                "kind": step.kind,
                "shown": step.shown,
                "uri": step.uri,
                "title": step.title,
            })
        })
        .collect()
}

/// One Instance of `list` as the header writes it, named by its URI and
/// its path said as every surface names and says them, how long it ran
/// counted to `now` where it still runs.
fn instance(list: &WorkProcessInstances, one: &WorkProcessInstance, now: i64) -> Value {
    let uri = InstanceUri::listed(list, one);
    let path = InstancePath::of(&one.path);
    let ran = duration_nanos(one, now);
    json!({
        "instance": one.instance,
        "expected_completion_unix_nanos": one.expected_completion_unix_nanos,
        "uri": uri.uri,
        "uri_steps": steps(&uri),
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
        "path": one.path.iter().map(|hop| json!({
            "step": hop.step,
            "node": hop.node,
            "definition": hop.definition,
            "port": hop.port,
            "message": hop.message,
            "journey": hop.journey,
            "at_unix_nanos": hop.at_unix_nanos,
            "said": said(hop),
            "uri": instance_uri::hop(hop),
        })).collect::<Vec<_>>(),
        "path_shown": path.shown,
        "path_title": path.title,
        "updated_unix_nanos": one.updated_unix_nanos,
        "started_unix_nanos": one.started_unix_nanos,
        "stopped_unix_nanos": one.stopped_unix_nanos,
        "duration_nanos": ran,
        "duration": english::lasted(ran),
    })
}

/// A list of each Definition's Instances as the header writes it.
#[cfg(feature = "node")]
pub(crate) fn listed<'a>(lists: impl Iterator<Item = &'a WorkProcessInstances>) -> String {
    listed_with(lists, &[])
}

fn listed_with<'a>(
    lists: impl Iterator<Item = &'a WorkProcessInstances>,
    populations: &[observe::process_lifecycle::ProcessPopulation],
) -> String {
    let lists: Vec<&WorkProcessInstances> = lists.collect();
    let lifecycle =
        crate::surface::process_monitor::ProcessMonitor::with_populations(&lists, populations);
    let now = observe::now_unix_nanos();
    let written = |list: &WorkProcessInstances| {
        let uri = InstanceUri::definition(list);
        let instances = list.instances.iter().map(|one| instance(list, one, now));
        object([
            ("node", json!(list.node)),
            ("kind", json!(list.kind)),
            ("kind_name", json!(kind_name(list.kind))),
            ("work_process", json!(list.work_process)),
            ("port", json!(list.port)),
            ("uri", json!(uri.uri)),
            ("uri_steps", Value::Array(steps(&uri))),
            ("failed_count", json!(list.failed_count)),
            ("lifecycle", json!(list.lifecycle)),
            ("failed", json!(list.failed)),
            ("instances", instances.collect()),
        ])
    };
    object([
        (
            "work_process_instances",
            lists.into_iter().map(written).collect(),
        ),
        ("lifecycle", json!(lifecycle)),
        ("process_populations", json!(populations)),
    ])
    .to_string()
}

/// The Instances of the Definition `work_process` names (empty: every one) —
/// a Work Process, a Receive Location or a Send Location — of every node in
/// this process at or beneath `node` (empty: all), read from the Ledger, at
/// most `most` of each (0: `work_step::INSTANCE_PAGE`, a hundred), as
/// `runtime::work_step::WorkStep::instances` and `located_instances` read
/// them; `XMIP_E_IO` with why where the Ledger did not answer.
///
/// # Safety
/// `node` and `work_process` point at their stated length of readable
/// bytes; `out` has room for `cap` bytes; `out_len` is writable.
#[unsafe(no_mangle)]
#[cfg(feature = "node")]
pub unsafe extern "C" fn xmip_instances_v1(
    node: Str<'_>,
    work_process: Str<'_>,
    most: u32,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        let strings = [node, work_process];
        // SAFETY: the caller upholds the header's contract on both strings.
        let Some([node, work_process]) = (unsafe { texts(strings) }) else {
            return status::MALFORMED;
        };
        let said = instances(node, work_process, most).map(|lists| listed(lists.iter()));

        // SAFETY: `out` and `out_len` per the contract.
        unsafe { tell(said, out, cap, out_len) }
    })
}

/// Each Definition's Instances, as [`xmip_instances_v1`] lists them: the
/// Work Processes', then the Receive Locations' and Send Locations'; or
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
        for (kind, name, _) in step.located() {
            if work_process.is_empty() || name == work_process {
                lists.push(
                    step.located_instances(*kind, name, most)
                        .map_err(Refusal::io_said)?,
                );
            }
        }
    }
    Ok(lists)
}

/// What a read publication carries of Instances: the Work Processes', the
/// Receive Locations' and the Send Locations'.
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
        let text = listed_with(
            read.publication.work_process_instances.iter(),
            &read.publication.process_populations,
        );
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
    use observe::work_process_instance::{InstanceHop, InstanceKind};

    use super::*;
    use crate::surface::instance_path::node_name;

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
        let mut buffer = Vec::new();
        let mut length = 0usize;
        let read = |buffer: &mut [u8], length: &mut usize| {
            // SAFETY: every pointer is this test's own, alive for the call.
            unsafe {
                xmip_instances_v1(
                    Str::new(&node),
                    Str::empty(),
                    0,
                    buffer.as_mut_ptr(),
                    buffer.len(),
                    length,
                )
            }
        };
        assert_eq!(read(&mut buffer, &mut length), status::OK);
        buffer.resize(length, 0);
        assert_eq!(read(&mut buffer, &mut length), status::OK);
        let said: Value =
            serde_json::from_slice(&buffer[..length]).expect("the Instances should be JSON");
        assert_eq!(said["work_process_instances"], json!([]));

        let list_node = node.clone();
        let list = WorkProcessInstances {
            lifecycle: None,
            node,
            kind: InstanceKind::WorkProcess,
            work_process: "Order in parts".to_string(),
            port: String::new(),
            instances: vec![WorkProcessInstance {
                instance: "i".to_string(),
                state: "waiting".to_string(),
                waits_for: "message or time".to_string(),
                until_unix_nanos: Some(9),
                correlations: vec![["Order".to_string(), "A-1001".to_string()]],
                values: vec![["Delivered".to_string(), "2".to_string()]],
                path: vec![InstanceHop {
                    step: "work-processed".to_string(),
                    node: list_node,
                    definition: "Order in parts".to_string(),
                    port: String::new(),
                    message: "m".to_string(),
                    journey: "i".to_string(),
                    at_unix_nanos: 5,
                }],
                started_unix_nanos: 4,
                stopped_unix_nanos: Some(9),
                ..WorkProcessInstance::default()
            }],
            failed_count: 1,
            failed: vec![observe::XmipFailedMessage {
                journey: "j".to_string(),
                sequence: 4,
                reason: "threw offline".to_string(),
            }],
        };
        let read: Value = serde_json::from_str(&listed(std::iter::once(&list)))
            .expect("a list of Instances should be JSON");
        let first = &read["work_process_instances"][0];
        assert_eq!(first["work_process"], "Order in parts");
        assert_eq!(first["kind"], "work-process");
        assert_eq!(first["kind_name"], "Work Process");
        assert_eq!(first["failed_count"], 1);
        assert_eq!(first["failed"][0]["journey"], "j");
        let process = InstanceUri::definition(&list);
        assert_eq!(first["uri"], process.uri.as_str());
        assert_eq!(first["uri_steps"].as_array().map(Vec::len), Some(3));
        let one = &first["instances"][0];
        let uri = InstanceUri::listed(&list, &list.instances[0]);
        assert_eq!(one["uri"], format!("{}/Instance/i", process.uri));
        let named: Vec<&Value> = one["uri_steps"].as_array().into_iter().flatten().collect();
        assert_eq!(named.len(), uri.steps.len(), "every step of it");
        for (step, said) in uri.steps.iter().zip(named) {
            assert_eq!(said["kind"], step.kind.as_str());
            assert_eq!(said["shown"], step.shown.as_str());
            assert_eq!(said["uri"], step.uri.as_str());
            assert_eq!(said["title"], step.title.as_str());
        }
        assert_eq!(one.get("heading"), None, "the URI replaces the heading");
        assert_eq!(
            one["path"][0]["uri"],
            process.uri.as_str(),
            "its hop's Definition"
        );
        assert_eq!(one["state"], "waiting");
        assert_eq!(one["until_unix_nanos"], 9);
        assert_eq!(one["correlations"][0], json!(["Order", "A-1001"]));
        assert_eq!(one["values"][0], json!(["Delivered", "2"]));
        assert_eq!(one["path"][0]["step"], "work-processed");
        assert_eq!(one["path"][0]["at_unix_nanos"], 5);
        assert_eq!(
            one["path"][0]["said"], one["path_title"],
            "its one step in words"
        );
        assert_eq!(one["path_shown"], node_name(&list.instances[0].path[0]));
        assert_eq!(
            one["path_title"],
            format!(
                "work-processed by Order in parts on {}",
                one["path_shown"].as_str().unwrap_or("")
            )
        );
        assert_eq!(
            one.get("turns"),
            None,
            "the path replaces the count of turns"
        );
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
