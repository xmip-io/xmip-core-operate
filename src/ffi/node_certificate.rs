//! `xmip_operate.h` section 22: a node's certificate from the cluster's own
//! authority, issued on the operator's machine for a node an environment
//! template puts on a machine of its own (ADR-0015, amendment 2026-10-21):
//! `provision::node::issue_into`. A forwarder only: the rules are the
//! capability's. A node's build only, as section 19's signing.
#![expect(
    unsafe_code,
    reason = "the export reads the texts a surface handed over and writes its answer where it \
              was told"
)]

use std::path::Path;

use abi::ffi::{Str, status};
use serde_json::json;

use crate::Refusal;
use crate::ffi::text::{tell, texts};

/// The authority kept in the folder `authority` — made there, called
/// `name`, where none is kept — and a fresh key and certificate for the node
/// `node` under it, for every name in `names` (comma separated) and the
/// node's own, written into `folder` as `node.pem`, `node.key` and
/// `anchors.pem`, private files. The answer is JSON,
/// `{"certificate","key","anchors"}`, the three files' paths;
/// `XMIP_E_INVALID` with the refusal.
///
/// # Safety
/// The strings point at their stated lengths of readable bytes; `out` has
/// room for `cap` bytes and `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_node_issue_v1(
    authority: Str<'_>,
    name: Str<'_>,
    node: Str<'_>,
    names: Str<'_>,
    folder: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        let strings = [authority, name, node, names, folder];
        // SAFETY: the caller upholds the header's contract on every string.
        let Some([authority, name, node, names, folder]) = (unsafe { texts(strings) }) else {
            return status::MALFORMED;
        };
        let issued = issued(Path::new(authority), name, node, names, Path::new(folder));
        // SAFETY: `out` has room for `cap` bytes and `out_len` is writable.
        unsafe { tell(issued, out, cap, out_len) }
    })
}

/// `provision::node::issue_into`, its three files' paths as the header's
/// JSON.
fn issued(
    authority: &Path,
    name: &str,
    node: &str,
    names: &str,
    folder: &Path,
) -> Result<String, Refusal> {
    let names: Vec<String> = names
        .split(',')
        .map(str::trim)
        .filter(|one| !one.is_empty())
        .map(str::to_string)
        .collect();
    let written =
        provision::node::issue_into(authority, name, node, &names, folder, provision::now())
            .map_err(|refused| Refusal::Invalid(refused.message))?;
    Ok(json!({
        "certificate": written.certificate.display().to_string(),
        "key": written.key.display().to_string(),
        "anchors": written.anchor.display().to_string(),
    })
    .to_string())
}

#[cfg(test)]
mod tests {
    use std::assert_matches;

    use super::*;

    #[test]
    fn a_node_is_issued_into_a_folder_and_one_unnamed_is_refused() {
        let base = file::temporary::Folder::new("operate-ffi-node");
        let authority = base.join("authority").display().to_string();
        let folder = base.join("node").display().to_string();
        let mut room = vec![0u8; 8192];
        let mut length = 0usize;
        // SAFETY: every string is borrowed for the call and the room is ours.
        let code = unsafe {
            xmip_node_issue_v1(
                Str::new(&authority),
                Str::new("test authority"),
                Str::new("node"),
                Str::new("node.example, cluster.example"),
                Str::new(&folder),
                room.as_mut_ptr(),
                room.len(),
                &raw mut length,
            )
        };
        let answer = String::from_utf8_lossy(&room[..length]).to_string();
        assert_eq!(code, status::OK, "{answer}");
        let written: serde_json::Value =
            serde_json::from_str(&answer).expect("an issue should answer JSON");
        for file in ["certificate", "key", "anchors"] {
            let path = written[file]
                .as_str()
                .expect("the answer should name each file");
            assert_matches!(std::fs::exists(path), Ok(true), "{file} at {path}");
        }

        // SAFETY: as above.
        let refused = unsafe {
            xmip_node_issue_v1(
                Str::new(&authority),
                Str::new("test authority"),
                Str::new(" "),
                Str::empty(),
                Str::new(&folder),
                room.as_mut_ptr(),
                room.len(),
                &raw mut length,
            )
        };
        assert_eq!(refused, status::INVALID);
    }
}
