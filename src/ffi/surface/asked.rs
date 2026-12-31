//! What a surface is asked to do, in section 28.2's one asking shape: an
//! action of a type on objects of it, a scope paused or resumed, the
//! Messages that failed listed, a node's secrets listed or one set — each
//! as the caller a surface holds (0: this side), what is asked as JSON in,
//! what came of it as JSON out.
#![expect(
    unsafe_code,
    reason = "each export reads a surface's handle and the texts it handed over, and writes the \
              answer where it was told"
)]

use abi::ffi::{Str, status};
use abi::operate::surface::Surface as Handle;
use abi::operate::words::outcome::{ASKED, REFUSED, TAKEN, UNCERTAIN};
use serde::Deserialize;
use serde_json::{Value, json};

use super::Held;
use crate::Refusal;
use crate::ffi::text::{json_of, object, scope_text, tell, with_held};
use crate::surface::acted::{ActOutcome, Acted, ScopeAction};
use crate::surface::choice::Chosen;
use crate::surface::failed_message_list::{FailedPort, XmipFailedMessageList};

/// Read the surface and both texts, answer, and write the answer or the
/// refusal: `XMIP_OK` with the answer, the refusal with its own status
/// (section 3); `XMIP_E_INVALID` for no handle and `XMIP_E_MALFORMED` for a
/// text that is not UTF-8, nothing written.
///
/// # Safety
/// `surface` is a live handle; `input` and `argument` point at their stated
/// lengths; `out` has room for `cap` bytes; `out_len` is writable.
pub(super) unsafe fn asking(
    surface: *const Handle,
    (input, argument): (Str<'_>, Str<'_>),
    (out, cap, out_len): (*mut u8, usize, *mut usize),
    answering: impl FnOnce(&Held, &str, &str) -> Result<String, Refusal>,
) -> i32 {
    abi::guarded(status::PANIC, || {
        let asked = |held: &Held| {
            // SAFETY: per the contract above.
            let (Some(input), Some(argument)) = (unsafe { scope_text(input) }, unsafe {
                scope_text(argument)
            }) else {
                return status::MALFORMED;
            };
            // SAFETY: per the contract above.
            unsafe { tell(answering(held, input, argument), out, cap, out_len) }
        };
        // SAFETY: per the contract above.
        unsafe { with_held(surface, status::INVALID, asked) }
    })
}

/// A scope paused or resumed, as a surface asks it.
#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct ControlAsked {
    scope: String,
    action: String,
    who: String,
}

/// The Messages that failed at or beneath a scope, a page of them.
#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct FailedAsked {
    scope: String,
    from: u64,
    most: u32,
}

/// A secret set through a node: which node, its name and its kind.
#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct SecretAsked {
    node: String,
    name: String,
    kind: String,
}

/// An action of a type on objects of it (`xmip_operate.h` section 30;
/// ADR-0052, amendment 2026-12-09), the input
/// `{"action","objects":[{"node","target","expected"}]}`, as `caller`:
/// `{"results":[{"node","target","outcome","said"}]}` in the objects'
/// order, each outcome `XMIP_ACTED_TAKEN`, `_ASKED`, `_REFUSED` or
/// `_UNCERTAIN` (section 28.3). Each node is asked once, carrying every object of its own. A
/// snapshot takes no act and says why of each.
///
/// # Safety
/// As `asking`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_surface_act_v1(
    surface: *const Handle,
    caller: u64,
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    unsafe {
        asking(
            surface,
            (input, argument),
            (out, cap, out_len),
            |held, input, _| {
                let (action, objects) = crate::surface::asked(input)?;
                let acted = match &*held.surface {
                    Chosen::Listener(node) => node.act_as(caller, action, &objects),
                    Chosen::Snapshot(snapshot) => {
                        crate::surface::OperatorSurface::act(snapshot, action, &objects, "")
                    }
                };
                let results = objects
                    .iter()
                    .zip(&acted)
                    .map(|(object, acted)| {
                        let mut one = said(acted);
                        one["node"] = Value::String(object.node.clone());
                        one["target"] = Value::String(object.target.clone());
                        one
                    })
                    .collect();
                Ok(object([("results", results)]).to_string())
            },
        )
    }
}

/// Pause or resume a scope, the input `{"scope","action","who"}`, the
/// action `pause` or `resume`, asked as `caller` at the door of the node
/// it is on (ADR-0014, amendment 2026-12-09): `{"applied","outcome",
/// "result"}`, the outcome `XMIP_ACTED_TAKEN`, `_ASKED`, `_REFUSED`
/// or `_UNCERTAIN` (section 28.3). A snapshot takes no pause and says why.
///
/// # Safety
/// As `asking`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_surface_control_v1(
    surface: *const Handle,
    caller: u64,
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    unsafe {
        asking(
            surface,
            (input, argument),
            (out, cap, out_len),
            |held, input, _| {
                let asked: ControlAsked = json_of(input, "")?;
                let action = match asked.action.as_str() {
                    "pause" => ScopeAction::Pause,
                    "resume" => ScopeAction::Resume,
                    _ => return Err(Refusal::from("the action is pause or resume")),
                };
                let done = match &*held.surface {
                    Chosen::Listener(node) => node.control_as(caller, &asked.scope, action),
                    Chosen::Snapshot(snapshot) => crate::surface::OperatorSurface::control(
                        snapshot,
                        &asked.scope,
                        action,
                        &asked.who,
                    ),
                };
                let outcome = code(done.outcome);
                Ok(
                    json!({ "applied": done.applied, "outcome": outcome, "result": done.result })
                        .to_string(),
                )
            },
        )
    }
}

/// The Messages that failed at or beneath a scope, the input
/// `{"scope","from","most"}`: each Port's page from `from`, at most `most`
/// (0: every one carried), as `{"failed_messages":[...],"listed","failure"}`
/// in section 16's shape.
///
/// # Safety
/// As `asking`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_surface_failed_v1(
    surface: *const Handle,
    _caller: u64,
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    unsafe {
        asking(
            surface,
            (input, argument),
            (out, cap, out_len),
            |held, input, _| {
                let asked: FailedAsked = json_of(input, "")?;
                let failed =
                    held.surface
                        .surface()
                        .failed_messages(&asked.scope, asked.from, asked.most);
                Ok(listed(&failed).to_string())
            },
        )
    }
}

/// The secrets the node at the input keeps, never a value, asked as
/// `caller`: `{"secrets":[{"name","kind","set_unix_nanos","set_by"}]}`; the
/// refusal where they were not listed.
///
/// # Safety
/// As `asking`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_surface_secrets_v1(
    surface: *const Handle,
    caller: u64,
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    unsafe {
        asking(
            surface,
            (input, argument),
            (out, cap, out_len),
            |held, node, _| {
                let listed = match &*held.surface {
                    Chosen::Listener(listener) => listener.secrets_as(caller, node)?,
                    Chosen::Snapshot(snapshot) => {
                        crate::surface::OperatorSurface::secrets(snapshot, node)?
                    }
                };
                let secrets = listed
                    .iter()
                    .map(|secret| {
                        json!({
                            "name": secret.name,
                            "kind": secret.kind,
                            "set_unix_nanos": secret.set_unix_nanos,
                            "set_by": secret.set_by,
                        })
                    })
                    .collect();
                Ok(object([("secrets", secrets)]).to_string())
            },
        )
    }
}

/// Set a secret through a node, the input `{"node","name","kind"}`, the
/// value the argument — never written anywhere but to the node — asked as
/// `caller`: `{"applied","outcome","result"}`, the outcome `XMIP_ACTED_*`
/// (section 28.3).
///
/// # Safety
/// As `asking`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_surface_set_secret_v1(
    surface: *const Handle,
    caller: u64,
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    unsafe {
        asking(
            surface,
            (input, argument),
            (out, cap, out_len),
            |held, input, value| {
                let asked: SecretAsked = json_of(input, "")?;
                let set = match &*held.surface {
                    Chosen::Listener(node) => {
                        node.set_secret_as(caller, &asked.node, &asked.name, (&asked.kind, value))
                    }
                    Chosen::Snapshot(snapshot) => crate::surface::OperatorSurface::set_secret(
                        snapshot,
                        &asked.node,
                        &asked.name,
                        (&asked.kind, value),
                        "",
                    ),
                };
                let outcome = code(set.outcome);
                Ok(
                    json!({ "applied": set.applied, "outcome": outcome, "result": set.result })
                        .to_string(),
                )
            },
        )
    }
}

// What came of an act, as JSON.
fn said(acted: &Acted) -> Value {
    json!({ "outcome": code(acted.outcome), "said": acted.said })
}

// An outcome's code (section 28.3).
const fn code(outcome: ActOutcome) -> i32 {
    match outcome {
        ActOutcome::Taken => TAKEN,
        ActOutcome::Asked => ASKED,
        ActOutcome::Refused => REFUSED,
        ActOutcome::Uncertain => UNCERTAIN,
    }
}

/// A list of the Messages that failed as section 16's JSON, with whether it
/// is one and why it was not answered.
pub(crate) fn listed(failed: &XmipFailedMessageList) -> Value {
    let port = |port: &FailedPort| {
        json!({
            "node": port.node,
            "send_port": port.send_port,
            "count": port.count,
            "next": port.next,
            "blocked": port.blocked,
            "messages": port.messages,
        })
    };
    object([
        ("failed_messages", failed.ports.iter().map(port).collect()),
        ("listed", json!(failed.listed)),
        ("failure", json!(failed.failure)),
    ])
}

/// How the surface stands, nothing asked of a node:
/// `{"connected","reason","gathers","declines"}` — whether its node answered
/// when last asked (a snapshot: whether its file is there), why not where it
/// did not or why what is published does not read, whether it follows the
/// cluster's view its node gathers, and why it declines every act,
/// empty where an act is asked at a node's door (`OperatorSurface::declines`).
///
/// # Safety
/// As `asking`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_surface_standing_v1(
    surface: *const Handle,
    _caller: u64,
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    unsafe {
        asking(
            surface,
            (input, argument),
            (out, cap, out_len),
            |held, _, _| {
                let (connected, reason, gathers) = match &*held.surface {
                    Chosen::Listener(node) => node.standing(),
                    Chosen::Snapshot(snapshot) => {
                        let (exists, reason) = snapshot.standing();
                        (exists, reason, false)
                    }
                };
                let declines = held.surface.surface().declines().unwrap_or_default();
                Ok(json!({
                    "connected": connected,
                    "reason": reason,
                    "gathers": gathers,
                    "declines": declines,
                })
                .to_string())
            },
        )
    }
}
