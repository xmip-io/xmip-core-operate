//! `xmip_operate.h` section 30: actions, what the type of an object does
//! (ADR-0052, amendment 2026-12-09). Every type Xmip declares and its
//! actions, written once as the descriptor every surface draws its action
//! bar from, and the preview an operator confirms: both `xmip-core-action`'s
//! static data and rules, laid out as JSON. Pure: no handle, any thread,
//! before, during and without a node.
#![expect(
    unsafe_code,
    reason = "each export reads the text a surface handed over and writes its answer where it \
              was told"
)]

use abi::ffi::{Str, status};
use action::preview::{Found, preview};
use action::{Action, ActionId, ObjectType, TYPES};
use serde::Deserialize;
use serde_json::{Value, json};

use crate::Refusal;
use crate::ffi::rule::refuse;
use crate::ffi::text::{scope_text, tell};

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

/// What a preview is asked with: the action by its identifier, and each
/// object it would act on.
#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct Asked {
    action: Option<u32>,
    #[serde(default)]
    objects: Vec<Object>,
}

/// One object a preview is asked on: the node that owns it, what it is
/// called there and the state it was found in, any left out empty.
#[derive(Default, Deserialize)]
#[serde(default, deny_unknown_fields)]
struct Object {
    node: String,
    target: String,
    state: String,
}

/// The preview `input` asks for — `{"action","objects":[{"node","target",
/// "state"}]}` — as section 30 lays it out.
///
/// # Errors
///
/// [`Refusal::Malformed`] for input that is not JSON of that shape, naming
/// what does not read; [`Refusal::Invalid`] for no action named, or none
/// Xmip declares.
pub fn previewed(input: &str) -> Result<String, Refusal> {
    let asked: Asked =
        serde_json::from_str(input).map_err(|unread| Refusal::Malformed(unread.to_string()))?;
    let action = asked
        .action
        .map(ActionId::from_wire)
        .ok_or("REFUSED: name an action by its identifier")?;
    let found: Vec<Found<'_>> = asked
        .objects
        .iter()
        .map(|one| Found {
            target: &one.target,
            state: &one.state,
        })
        .collect();
    let seen = preview(action, &found).ok_or("REFUSED: no action Xmip declares")?;
    let each: Vec<Value> = asked
        .objects
        .iter()
        .zip(&seen.objects)
        .map(|(one, applies)| {
            json!({
                "node": one.node,
                "target": one.target,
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
/// action on objects, as JSON. `XMIP_E_MALFORMED` with what does not read
/// for input that is not the header's JSON; `XMIP_E_INVALID` with the
/// refusal for no action named, or none Xmip declares.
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
        let Some(input) = (unsafe { scope_text(&input) }) else {
            return status::MALFORMED;
        };
        // SAFETY: per the contract above.
        unsafe { tell(previewed(input), out, cap, out_len) }
    })
}

#[cfg(test)]
mod tests {
    use super::*;
    use abi::operate::action as header;
    use action::{JOURNEY, SUBSCRIPTION};

    #[test]
    fn the_exports_have_the_headers_shapes() {
        let _: header::ActionTypesFn = xmip_action_types_v1;
        let _: header::ActionPreviewFn = xmip_action_preview_v1;
    }

    #[test]
    fn the_descriptor_carries_every_type_and_its_actions_by_identifier() {
        let described: Value =
            serde_json::from_str(&descriptor()).expect("the descriptor should be JSON");
        let types = described["types"]
            .as_array()
            .expect("the descriptor should list its types");
        assert_eq!(types.len(), TYPES.len());
        let journey = types
            .iter()
            .find(|one| one["word"] == "journey")
            .expect("the descriptor should carry a Journey");
        let names: Vec<&str> = journey["actions"]
            .as_array()
            .expect("a Journey should list its actions")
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
        let seen: Value = serde_json::from_str(
            &previewed(&input.to_string()).expect("a declared action should preview"),
        )
        .expect("a preview should be JSON");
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
        let refused = previewed(&none.to_string())
            .expect_err("an action Xmip does not declare should be refused");
        assert_eq!(refused.status(), status::INVALID);
    }

    #[test]
    fn a_preview_that_does_not_read_is_malformed_and_names_what() {
        let refused = previewed(r#"{"action":1,"objects":[{"node":"n","colour":"red"}]}"#)
            .expect_err("an object member no preview reads should be refused");
        assert_eq!(refused.status(), status::MALFORMED);
        assert!(refused.to_string().contains("colour"), "{refused}");

        let refused =
            previewed("not json").expect_err("text that is no JSON should be refused");
        assert_eq!(refused.status(), status::MALFORMED);

        let refused = previewed(r#"{"objects":[]}"#)
            .expect_err("a preview naming no action should be refused");
        assert_eq!(
            (refused.status(), refused.to_string().as_str()),
            (status::INVALID, "REFUSED: name an action by its identifier")
        );
    }
}
