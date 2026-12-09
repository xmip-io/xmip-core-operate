//! `xmip_operate.h` section 29, the Instances of a Work Process, a Receive
//! Location and a Send Location: listed from the Ledger or as a read
//! publication carries them, forwarded (ADR-0066, amendments 2026-11-25 and
//! 2026-12-09). A Resume or a Dismiss of a Message that failed at a Work
//! Process reaches a node through its operate listener's door and Xmip
//! Storage, as section 16's acts do, never here.
//!
//! The list is `runtime::work_step`'s. This writes one list's JSON, once,
//! for this process's nodes and for a read publication alike.
#![allow(unsafe_code)]

#[cfg(feature = "node")]
use abi::ffi::Str;
use abi::ffi::status;
use abi::operate::publication::Publication as Handle;
#[cfg(feature = "node")]
use node::Scope;
use observe::{WorkProcessInstance, WorkProcessInstances};
use serde_json::{Value, json};

use crate::ffi::publication::held;
use crate::ffi::rule::refuse;
#[cfg(feature = "node")]
use crate::ffi::text::scope_text;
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
    let history: Vec<Value> = one
        .history
        .iter()
        .map(|entry| {
            json!({
                "at_unix_nanos": entry.at_unix_nanos,
                "what": entry.what,
                "message": entry.message,
                "journey": entry.journey,
            })
        })
        .collect();
    json!({
        "instance": one.instance,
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
        "history": history,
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
pub(crate) fn listed<'a>(lists: impl Iterator<Item = &'a WorkProcessInstances>) -> String {
    let now = observe::now_unix_nanos();
    let lists: Vec<Value> = lists
        .map(|list| {
            let failed: Vec<Value> = list
                .failed
                .iter()
                .map(|failed| {
                    json!({
                        "journey": failed.journey,
                        "sequence": failed.sequence,
                        "reason": failed.reason,
                    })
                })
                .collect();
            let uri = InstanceUri::definition(list);
            json!({
                "node": list.node,
                "kind": list.kind,
                "kind_name": kind_name(list.kind),
                "work_process": list.work_process,
                "port": list.port,
                "uri": uri.uri,
                "uri_steps": steps(&uri),
                "failed_count": list.failed_count,
                "failed": failed,
                "instances": list
                    .instances
                    .iter()
                    .map(|one| instance(list, one, now))
                    .collect::<Vec<_>>(),
            })
        })
        .collect();
    json!({ "work_process_instances": lists }).to_string()
}

/// The Instances of the Definition `work_process` names (empty: every one) —
/// a Work Process, a Receive Location or a Send Location — of every node in
/// this process at or beneath `node` (empty: all), read from the Ledger, at
/// most `most` of each (0: `work_step::INSTANCE_PAGE`, a hundred), as
/// `runtime::work_step::WorkStep::instances` and `located_instances` read
/// them.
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
    // SAFETY: the caller's contract is this export's, passed on whole.
    abi::guarded(status::PANIC, || unsafe {
        instances_listed(node, work_process, most, out, cap, out_len)
    })
}

/// [`xmip_instances_v1`] within its guard.
#[cfg(feature = "node")]
unsafe fn instances_listed(
    node: Str,
    work_process: Str,
    most: u32,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller upholds the header's contract on both strings.
    let texts = unsafe { (scope_text(node), scope_text(work_process)) };
    let (Some(node), Some(work_process)) = texts else {
        return status::MALFORMED;
    };
    let (code, text) = match instances(node, work_process, most) {
        Ok(lists) => (status::OK, listed(lists.iter())),
        Err(failed) => (status::IO, failed),
    };

    // SAFETY: `out` and `out_len` per the contract.
    unsafe { refuse(&text, out, cap, out_len) };
    code
}

/// Each Definition's Instances, as [`xmip_instances_v1`] lists them: the
/// Work Processes', then the Receive Locations' and Send Locations'.
#[cfg(feature = "node")]
fn instances(
    node: &str,
    work_process: &str,
    most: u32,
) -> Result<Vec<WorkProcessInstances>, String> {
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
            lists.push(step.instances(&name, most)?);
        }
        for (kind, name, _) in step.located() {
            if work_process.is_empty() || name == work_process {
                lists.push(step.located_instances(*kind, name, most)?);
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
    // SAFETY: the caller's contract is this export's, passed on whole.
    abi::guarded(status::PANIC, || unsafe {
        publication_instances(publication, out, cap, out_len)
    })
}

/// [`xmip_publication_instances_v1`] within its guard.
unsafe fn publication_instances(
    publication: *const Handle,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: per the contract above.
    let Some(read) = (unsafe { held(publication) }) else {
        return status::INVALID;
    };
    let text = listed(read.publication.work_process_instances.iter());

    // SAFETY: `out` and `out_len` per the contract.
    unsafe { refuse(&text, out, cap, out_len) };
    status::OK
}

#[cfg(all(test, feature = "node"))]
mod tests {
    use observe::work_process_instance::{InstanceHop, InstanceKind};

    use super::*;
    use crate::ffi::text::borrow;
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
        let said: Value = serde_json::from_slice(&buffer[..length]).expect("JSON");
        assert_eq!(said["work_process_instances"], json!([]));

        let list_node = node.clone();
        let list = WorkProcessInstances {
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
                    node: list_node.clone(),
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
            failed: vec![observe::FailedMessage {
                journey: "j".to_string(),
                sequence: 4,
                reason: "threw offline".to_string(),
            }],
        };
        let read: Value = serde_json::from_str(&listed(std::iter::once(&list))).expect("JSON");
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
