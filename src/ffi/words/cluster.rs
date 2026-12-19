//! A cluster as every surface shows it, from its JSON in section 10's
//! shape: `operate::surface::cluster_named`'s rule, for the surfaces in
//! another language (ADR-0028, amendment 2026-11-28).
#![expect(
    unsafe_code,
    reason = "the export reads the text a surface handed over and writes its answer where it \
              was told"
)]

use abi::ffi::Str;
use observe::Naming;
use serde::Deserialize;
use serde_json::json;

use crate::Refusal;
use crate::ffi::text::{answer, json_of};
use crate::surface::cluster_named::ClusterNamed;

/// `xmip_cluster_said_v1`: the cluster `input` names — `{"name",
/// "short_name", "file"}`, each a string, any left out empty — as
/// `{"shown", "title", "selection_title"}`: what a surface shows for it, and the tooltip
/// beside it.
///
/// # Safety
/// As section 10's shape: both texts readable for their lengths; `out` has
/// room for `cap` bytes; `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_cluster_said_v1(
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is `answer`'s, passed on whole.
    unsafe {
        answer(input, argument, out, cap, out_len, |input, _| {
            cluster_said(input)
        })
    }
}

/// The cluster a surface names, each field left out empty, as the header
/// says; a field it does not know is refused.
#[derive(Default, Deserialize)]
#[serde(deny_unknown_fields, default)]
struct Given {
    name: String,
    short_name: String,
    file: String,
}

fn cluster_said(input: &str) -> Result<String, Refusal> {
    let given: Given = json_of(input, "not a cluster: ")?;
    let named = ClusterNamed {
        name: given.name,
        naming: Naming {
            short_name: given.short_name,
            file: given.file,
        },
    };
    Ok(json!({ "shown": named.shown(), "title": named.title(),
        "selection_title": named.selection_title() })
    .to_string())
}

#[cfg(test)]
mod tests {
    use super::*;
    use abi::ffi::status;
    use abi::operate::words::SaidFn;
    use serde_json::Value;

    #[test]
    fn the_export_has_the_shape_the_binding_declares_and_says_the_rule() {
        let _: SaidFn = xmip_cluster_said_v1;
        let cluster = configure::fixture::test_cluster();
        let input = json!({ "name": cluster.name, "short_name": "Ab", "file": "c/a.xmip" });
        let said: Value = serde_json::from_str(
            &cluster_said(&input.to_string()).expect("the cluster should be said"),
        )
        .expect("the answer should be JSON");
        assert_eq!(said["shown"], "Ab");
        assert_eq!(said["selection_title"], "Cluster: a.xmip, c/a.xmip");
        assert_eq!(
            said["title"],
            format!(
                "a · short name Ab · cluster {} · from c/a.xmip",
                cluster.name
            )
        );
        let bare: Value = serde_json::from_str(
            &cluster_said(&json!({ "name": cluster.name }).to_string())
                .expect("a cluster of its name alone should be said"),
        )
        .expect("the answer should be JSON");
        assert_eq!(bare["shown"], cluster.name);
        for refused in ["not json", r#"{"name":"a","colour":"green"}"#] {
            let refusal = cluster_said(refused).expect_err("should be refused");
            assert_eq!(refusal.status(), status::MALFORMED, "{refusal}");
        }
    }
}
