//! A run's line and what it started each node with, and a node's
//! declaration as a surface says it, each from its JSON in section 10's
//! shape: `operate::surface::run_header`'s and `node_capability`'s.
#![expect(
    unsafe_code,
    reason = "each export reads the text a surface handed over and writes its answer where it \
              was told"
)]

use abi::ffi::Str;
use observe::Run;
use serde::Deserialize;
use serde_json::{Value, json};

use crate::Refusal;
use crate::ffi::text::answer;
use crate::surface::node_capability::NodeCapability;
use crate::surface::run_header::RunHeader;

/// `xmip_run_said_v1`: the run `input` says — `observe::Run`'s JSON,
/// `cluster`, `tests`, `nodes`, `roles`, `capabilities`, `real`,
/// `stress` — as `{"said", "line", "started": [{"node", "roles",
/// "capabilities", "refusal"}]}`, one started node for each of its roles'
/// entries.
///
/// # Safety
/// As section 10's shape: both texts readable for their lengths; `out` has
/// room for `cap` bytes; `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_run_said_v1(
    input: Str,
    argument: Str,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is `answer`'s, passed on whole.
    unsafe {
        answer(input, argument, out, cap, out_len, |input, _| {
            run_said(input)
        })
    }
}

fn run_said(input: &str) -> Result<String, Refusal> {
    let run: Run = serde_json::from_str(input)
        .map_err(|failure| Refusal::Malformed(format!("not a run: {failure}")))?;
    let header = RunHeader::from(Some(&run));
    let started: Vec<Value> = run
        .roles
        .iter()
        .map(|entry| {
            let node = NodeCapability::started(entry).node;
            let capability = header.capability(&node);
            json!({
                "node": capability.node,
                "roles": capability.roles,
                "capabilities": capability.capabilities,
                "refusal": capability.refusal,
            })
        })
        .collect();

    Ok(json!({ "said": header.said(), "line": header.line(), "started": started }).to_string())
}

/// `xmip_capability_said_v1`: a node's declaration `input` —
/// `{"node", "roles", "capabilities", "published", "refusal"}`, and its
/// `evidence` where a surface has it; `refusal` left out where there is
/// none — as a surface says it: `{"said", "words", "line", "purpose",
/// "stages", "named", "origin"}`, `named` its Node capabilities in one
/// phrase.
///
/// # Safety
/// As section 10's shape: both texts readable for their lengths; `out` has
/// room for `cap` bytes; `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_capability_said_v1(
    input: Str,
    argument: Str,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is `answer`'s, passed on whole.
    unsafe {
        answer(input, argument, out, cap, out_len, |input, _| {
            capability_said(input)
        })
    }
}

/// A node's declaration as a surface hands it.
#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct Declared {
    node: String,
    roles: Vec<String>,
    capabilities: Vec<String>,
    published: bool,
    #[serde(default)]
    evidence: String,
    #[serde(default)]
    refusal: String,
}

fn capability_said(input: &str) -> Result<String, Refusal> {
    let given: Declared = serde_json::from_str(input)
        .map_err(|failure| Refusal::Malformed(format!("not a declaration: {failure}")))?;
    let capability = NodeCapability {
        node: given.node,
        roles: given.roles,
        capabilities: given.capabilities,
        published: given.published,
        evidence: given.evidence,
        refusal: given.refusal,
    };

    Ok(json!({
        "said": capability.said(),
        "words": capability.words(),
        "line": capability.line(),
        "purpose": capability.purpose(),
        "stages": capability.stages(),
        "named": capability.named(),
        "origin": capability.origin(),
    })
    .to_string())
}

#[cfg(test)]
mod tests {
    use super::*;
    use abi::ffi::status;
    use abi::operate::words::SaidFn;

    #[test]
    fn the_exports_have_the_shape_the_binding_declares() {
        let _: SaidFn = xmip_run_said_v1;
        let _: SaidFn = xmip_capability_said_v1;
    }

    #[test]
    fn a_run_is_said_with_each_node_it_started_and_a_declaration_in_its_words() {
        let test = configure::fixture::test_cluster();
        let a = &test.with_role("receiving").name;
        let b = &test
            .nodes
            .iter()
            .find(|node| &node.name != a)
            .expect("the test cluster should have a second node")
            .name;
        let run = json!({
            "cluster": test.name, "tests": ["t"], "nodes": [a, b],
            "roles": [format!("{a}=receiving"), format!("{b}=fly")],
            "capabilities": [format!("{a}=online")], "stress": "light",
        })
        .to_string();
        let said: Value =
            serde_json::from_str(&run_said(&run).expect("the run should be said"))
                .expect("the answer should be JSON");

        assert_eq!(
            said["line"],
            format!(
                "t · {} · nodes {a}=receiving {b}=fly · Node capabilities {a}=online · light",
                test.name
            )
        );
        assert_eq!(said["started"][0]["capabilities"], json!(["online"]));
        assert_eq!(said["started"][0]["roles"], json!(["receiving"]));
        assert!(
            said["started"][1]["refusal"]
                .as_str()
                .is_some_and(|it| !it.is_empty())
        );

        let declared = json!({
            "node": a, "roles": ["receiving"], "capabilities": ["online", "erp-direct"],
            "published": true
        })
        .to_string();
        let said: Value = serde_json::from_str(
            &capability_said(&declared).expect("the declaration should be said"),
        )
        .expect("the answer should be JSON");
        assert_eq!(said["line"], "receiving · online, erp-direct");
        assert_eq!(said["named"], "online, erp-direct");
        assert_eq!(said["origin"], "published by the node");
        assert_eq!(said["stages"], json!(["receive"]));
        assert_eq!(
            run_said("not json").map_err(|refusal| refusal.status()),
            Err(status::MALFORMED)
        );

        let unnamed = json!({ "roles": [], "capabilities": [], "published": false });
        let refusal = capability_said(&unnamed.to_string())
            .expect_err("a declaration naming no node should be refused");
        assert!(refusal.to_string().contains("node"), "{refusal}");
    }
}
