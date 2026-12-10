use abi::ffi::{Str, status};
use abi::operate::surface as declared;
use serde_json::Value;

use super::node;
use crate::ffi::surface::chosen::{
    xmip_surface_decided_v1, xmip_surface_local_refusal_v1, xmip_surface_named_v1,
    xmip_surface_port_at_v1, xmip_surface_remote_refusal_v1, xmip_surface_unlisted_v1,
};

fn said(export: declared::SaidFn, input: &str, argument: &str) -> (i32, String) {
    let mut out = vec![0_u8; 4096];
    let mut len = 0_usize;
    // SAFETY: two borrowed strings, a buffer of its stated room and a
    // writable length.
    let code = unsafe {
        export(
            Str::new(input),
            Str::new(argument),
            out.as_mut_ptr(),
            out.len(),
            &raw mut len,
        )
    };
    out.truncate(len);
    (
        code,
        String::from_utf8(out).expect("the answer should be UTF-8"),
    )
}

#[test]
fn a_line_over_a_document_is_decided_in_the_table_s_own_words() {
    let line = r#"{"asked":"line","kept":false,"base":"/b"}"#;
    let (code, chosen) = said(
        xmip_surface_decided_v1,
        line,
        r#"{"Surface":"local","Local":"xmip-a"}"#,
    );
    // Read as JSON, never compared as text: a map's order is serde_json's,
    // and another crate in the estate's one workspace may turn on its
    // `preserve_order`.
    assert_eq!(code, status::OK);
    assert_eq!(
        serde_json::from_str::<Value>(&chosen).expect("the choice should be JSON"),
        serde_json::json!({ "endpoint": "xmip-a", "surface": "local" })
    );

    let (code, refused) = said(
        xmip_surface_decided_v1,
        r#"{"asked":"host","kept":false,"base":""}"#,
        r#"{"Surface":"x"}"#,
    );
    assert_eq!(code, status::INVALID);
    assert_eq!(
        refused,
        "Xmip:Surface is \"x\"; it is \"local\", \"snapshot\" or \"remote\""
    );

    // A cluster asked without its place is refused, never the first.
    let (code, refused) = said(
        xmip_surface_decided_v1,
        r#"{"asked":"cluster","kept":false,"base":""}"#,
        "",
    );
    assert_eq!(code, status::MALFORMED, "{refused}");
    assert!(refused.contains("cluster"), "{refused}");

    let (code, named) = said(
        xmip_surface_named_v1,
        r#"{"certificate":"c.pem","kept":false}"#,
        "",
    );
    assert_eq!(code, status::INVALID);
    assert!(named.contains("named together"), "{named}");

    let (_, unlisted) = said(
        xmip_surface_unlisted_v1,
        r#"{"listed":false,"failure":"","scope":"s","source":"src"}"#,
        "",
    );
    assert!(unlisted.starts_with("NOT LISTED: src"), "{unlisted}");
    let at = node();
    let located = format!("{at}/SendPort/p/SendLocation/x");
    let (_, port) = said(xmip_surface_port_at_v1, &located, "");
    assert_eq!(
        serde_json::from_str::<Value>(&port).expect("the place should be JSON"),
        serde_json::json!({ "node": at.as_str(), "port": "p" })
    );
    assert_eq!(said(xmip_surface_remote_refusal_v1, "node1:7401", "").1, "");
    assert!(
        said(xmip_surface_local_refusal_v1, " ", "")
            .1
            .starts_with("A local node")
    );
}
