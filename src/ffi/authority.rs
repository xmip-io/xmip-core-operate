//! `xmip_operate.h` section 23: the cluster's authority kept in a folder,
//! and a node's certificate carried across an air gap (ADR-0034, amendment
//! 2026-10-22). One export, an act and its arguments as JSON, the answer as
//! JSON: every act is `crate::authority::act`'s, the one the command line
//! calls, and this reads what crossed and writes the answer. A node's build
//! only, as section 22.
#![expect(
    unsafe_code,
    reason = "the export reads the texts a surface handed over and writes its answer where it \
              was told"
)]

use abi::ffi::Str;
use serde_json::Value;

use crate::Refusal;
use crate::authority;
use crate::ffi::text::answer;

/// The act `act` on the arguments `arguments`, a JSON object, answered as
/// JSON in `out`; `XMIP_E_MALFORMED` with what does not read for arguments
/// that are not JSON, `XMIP_E_INVALID` with the act's refusal in words.
///
/// # Safety
/// The strings point at their stated lengths of readable bytes; `out` has
/// room for `cap` bytes and `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_authority_v1(
    act: Str,
    arguments: Str,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    unsafe { answer(act, arguments, out, cap, out_len, acted) }
}

/// `crate::authority::act` on the arguments as JSON, none read as `{}`.
fn acted(act: &str, arguments: &str) -> Result<String, Refusal> {
    let given: Value =
        serde_json::from_str(if arguments.is_empty() { "{}" } else { arguments }).map_err(
            |failure| Refusal::Malformed(format!("the arguments are not a JSON object: {failure}")),
        )?;
    Ok(authority::act(act, &given)?.to_string())
}

#[cfg(test)]
mod tests {
    use std::path::Path;

    use abi::ffi::status;
    use serde_json::json;

    use super::*;
    use crate::ffi::text::borrow;

    fn shown(path: &Path) -> String {
        path.display().to_string()
    }

    fn asked(act: &str, arguments: &str) -> (i32, Value) {
        let mut room = vec![0u8; 65_536];
        let mut length = 0usize;
        // SAFETY: both strings are borrowed for the call and the room is ours.
        let code = unsafe {
            xmip_authority_v1(
                borrow(act),
                borrow(arguments),
                room.as_mut_ptr(),
                room.len(),
                &raw mut length,
            )
        };
        let said = String::from_utf8_lossy(&room[..length]).to_string();
        let value = serde_json::from_str(&said).unwrap_or(Value::String(said));
        (code, value)
    }

    fn acted_on(act: &str, arguments: &Value) -> (i32, Value) {
        asked(act, &arguments.to_string())
    }

    #[test]
    fn an_authority_is_set_up_and_a_node_carried_across_an_air_gap_is_registered_and_revoked() {
        let base = file::temporary::Folder::new("operate-ffi-authority");
        let authority = base.join("authority");
        let node = base.join("node");
        let (code, set) = acted_on(
            "set-up",
            &json!({
                "authority": shown(&authority),
                "name": "test cluster authority",
                "publish": "http://ca.example:8080",
            }),
        );
        assert_eq!(code, status::OK, "{set}");
        assert_eq!(set["published"], "http://ca.example:8080");

        let (code, asked_for) = acted_on(
            "request",
            &json!({ "node": "r1", "names": ["r1.example"], "folder": shown(&node) }),
        );
        assert_eq!(code, status::OK, "{asked_for}");
        let out = base.join("r1.pem");
        let (code, signed) = acted_on(
            "sign",
            &json!({
                "authority": shown(&authority),
                "request": asked_for["request"],
                "names": ["r1", "r1.example"],
                "out": shown(&out),
            }),
        );
        assert_eq!(code, status::OK, "{signed}");
        let (code, imported) = acted_on(
            "import",
            &json!({ "certificate": shown(&out), "folder": shown(&node) }),
        );
        assert_eq!(code, status::OK, "{imported}");
        assert_eq!(imported["anchorTaken"], true);

        let (code, read) = acted_on("read", &json!({ "certificate": imported["certificate"] }));
        assert_eq!(
            (code, read["standing"].as_str()),
            (status::OK, Some("current"))
        );
        let (code, revoked) = acted_on(
            "revoke",
            &json!({
                "authority": shown(&authority),
                "serial": signed["serial"],
                "reason": "keyCompromise",
            }),
        );
        assert_eq!(code, status::OK, "{revoked}");
        let (_, inspected) = acted_on("inspect", &json!({ "authority": shown(&authority) }));
        assert_eq!(inspected["list"]["revoked"], 1);
        assert_eq!(inspected["issued"][0]["standing"], "revoked");

        let (code, refused) = acted_on("rotate", &json!({}));
        assert_eq!(code, status::INVALID);
        assert!(refused.as_str().is_some_and(|said| said.contains("no act")));
        let anchor = base.join("anchor.cer");
        let export =
            json!({ "authority": shown(&authority), "path": shown(&anchor), "format": "der" });
        assert_eq!(acted_on("export", &export).0, status::OK);
        assert_eq!(
            acted_on("export", &export).0,
            status::INVALID,
            "never over a file"
        );
    }

    #[test]
    fn arguments_that_are_not_json_are_malformed_and_said() {
        let (code, refused) = asked("inspect", "not json");
        assert_eq!(code, status::MALFORMED);
        assert!(
            refused
                .as_str()
                .is_some_and(|said| said.starts_with("the arguments are not a JSON object: ")),
            "{refused}"
        );
    }
}
