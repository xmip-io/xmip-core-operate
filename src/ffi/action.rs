//! `xmip_operate.h` section 30: actions, what the type of an object does
//! (ADR-0052, amendment 2026-12-09). Every type Xmip declares and its
//! actions, written once as the descriptor every surface draws its action
//! bar from, and the preview an operator confirms: both `observe::action`'s
//! static data and rules, laid out as JSON. Pure: no handle, any thread,
//! before, during and without a node.
#![allow(unsafe_code)]

use abi::ffi::{Str, status};
use observe::action::preview::{Found, preview};
use observe::action::{Action, ActionId, ObjectType, TYPES};
use serde_json::{Value, json};

use crate::ffi::rule::refuse;
use crate::ffi::text::scope_text;

/// One action as the descriptor says it.
fn declared(action: &Action) -> Value {
    let otherwise: Vec<[&str; 2]> = action
        .otherwise
        .iter()
        .map(|(state, why)| [*state, *why])
        .collect();
    json!({
        "id": action.id.wire(),
        "kind": action.kind.word(),
        "kind_number": action.kind.number(),
        "name": action.name,
        "word": action.word(),
        "says": action.says,
        "who": action.who,
        "when": action.when,
        "otherwise": otherwise,
    })
}

/// One type and its actions as the descriptor says them.
fn typed(of: &ObjectType) -> Value {
    let actions: Vec<Value> = of.actions.iter().map(declared).collect();
    json!({
        "number": of.number,
        "word": of.word,
        "name": of.name,
        "called": of.called,
        "audited": of.audited,
        "key": of.key,
        "actions": actions,
    })
}

/// The descriptor: every type Xmip declares and its actions.
#[must_use]
pub fn descriptor() -> String {
    let types: Vec<Value> = TYPES.iter().map(|of| typed(of)).collect();
    json!({ "types": types }).to_string()
}

/// `xmip_action_types_v1`: every type Xmip declares and its actions, as
/// JSON.
///
/// # Safety
/// `out` has room for `cap` bytes; `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_action_types_v1(
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        // SAFETY: per the contract above.
        unsafe { refuse(&descriptor(), out, cap, out_len) };
        status::OK
    })
}

/// The preview `input` asks for — `{"action","objects":[{"node","target",
/// "state"}]}` — as section 30 lays it out.
///
/// # Errors
///
/// Why it does not read: not JSON, or no action Xmip declares.
pub fn previewed(input: &str) -> Result<String, String> {
    let asked: Value = serde_json::from_str(input).map_err(|error| error.to_string())?;
    let action = asked["action"]
        .as_u64()
        .and_then(|wire| u32::try_from(wire).ok())
        .map(ActionId::from_wire)
        .ok_or("REFUSED: name an action by its identifier")?;
    let objects = asked["objects"].as_array().map_or(&[][..], Vec::as_slice);
    let text = |one: &Value, key: &str| one[key].as_str().unwrap_or_default().to_string();
    let named: Vec<[String; 3]> = objects
        .iter()
        .map(|one| [text(one, "node"), text(one, "target"), text(one, "state")])
        .collect();
    let found: Vec<Found<'_>> = named
        .iter()
        .map(|[_, target, state]| Found { target, state })
        .collect();
    let seen = preview(action, &found).ok_or("REFUSED: no action Xmip declares")?;
    let each: Vec<Value> = named
        .iter()
        .zip(&seen.objects)
        .map(|([node, target, _], applies)| {
            json!({
                "node": node,
                "target": target,
                "applies": applies.is_ok(),
                "said": applies.as_ref().err().cloned().unwrap_or_default(),
            })
        })
        .collect();
    Ok(json!({
        "action": action.wire(),
        "type": seen.of.name,
        "kind": seen.action.kind.word(),
        "kind_number": seen.action.kind.number(),
        "name": seen.action.name,
        "asks": seen.asks,
        "acts": seen.acts(),
        "objects": each,
    })
    .to_string())
}

/// `xmip_action_preview_v1`: what an operator sees before confirming an
/// action on objects, as JSON. `XMIP_E_INVALID` with the refusal for no
/// action Xmip declares or an input that does not read.
///
/// # Safety
/// `input` points at its stated length; `out` has room for `cap` bytes;
/// `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_action_preview_v1(
    input: Str,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        // SAFETY: per the contract above.
        let Some(input) = (unsafe { scope_text(input) }) else {
            return status::MALFORMED;
        };
        let (code, text) = match previewed(input) {
            Ok(answer) => (status::OK, answer),
            Err(refusal) => (status::INVALID, refusal),
        };
        // SAFETY: per the contract above.
        unsafe { refuse(&text, out, cap, out_len) };
        code
    })
}

#[cfg(test)]
mod tests {
    use super::*;
    use abi::operate::action as header;
    use observe::action::{JOURNEY, SUBSCRIPTION};

    #[test]
    fn the_exports_have_the_headers_shapes() {
        let _: header::ActionTypesFn = xmip_action_types_v1;
        let _: header::ActionPreviewFn = xmip_action_preview_v1;
    }

    #[test]
    fn the_descriptor_carries_every_type_and_its_actions_by_identifier() {
        let described: Value = serde_json::from_str(&descriptor()).expect("JSON");
        let types = described["types"].as_array().expect("types");
        assert_eq!(types.len(), TYPES.len());
        let journey = types
            .iter()
            .find(|one| one["word"] == "journey")
            .expect("a Journey");
        let names: Vec<&str> = journey["actions"]
            .as_array()
            .expect("actions")
            .iter()
            .filter_map(|one| one["name"].as_str())
            .collect();
        assert_eq!(names, ["Resume", "Dismiss"], "no Retry: Resume is the act");
        assert_eq!(journey["actions"][0]["id"], JOURNEY.actions[0].id.wire());
        assert_eq!(journey["actions"][0]["kind"], "act");
    }

    #[test]
    fn a_preview_greys_what_does_not_apply_and_refuses_no_action() {
        let input = json!({
            "action": SUBSCRIPTION.actions[0].id.wire(),
            "objects": [
                { "node": "n", "target": "Orders", "state": "active" },
                { "node": "n", "target": "Billing", "state": "paused" },
            ],
        });
        let seen: Value =
            serde_json::from_str(&previewed(&input.to_string()).expect("read")).expect("JSON");
        assert_eq!(seen["acts"], 1);
        assert_eq!(seen["objects"][0]["applies"], true);
        assert_eq!(seen["objects"][1]["applies"], false);
        assert!(
            !seen["objects"][1]["said"]
                .as_str()
                .unwrap_or_default()
                .is_empty()
        );
        let none = json!({ "action": 0x0001_0063_u32, "objects": [] });
        assert!(previewed(&none.to_string()).is_err());
    }
}
