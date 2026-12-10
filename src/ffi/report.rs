//! `xmip_operate.h` section 25: every Report listed, and one opened
//! (ADR-0072, amendment 2026-11-10). The export only — what it answers is
//! `runtime::report`'s, over Xmip's own Reports carried into it first, the
//! Regulation Report offering every regulation, each in a module of its
//! own (`crate::reports`; amendment 2026-12-09), and the list's seam and
//! its answers are `xmip-core-report`'s. A node's build only, as section
//! 23.
//!
//! In `ffi/`, the one folder of this crate that may hold unsafe code
//! (ADR-0050, amendment 2026-11-16): it reads the act and the arguments a
//! surface handed over and writes its answer where it was told.
#![expect(
    unsafe_code,
    reason = "the export reads the act and the arguments a surface hands over and writes its \
              answer where it was told"
)]

use abi::ffi::{Str, status};

use crate::Refusal;
use crate::ffi::text::{tell, texts};
use runtime::report::{self, Unanswered};

/// `xmip_report_v1`: [`report::act`].
///
/// # Safety
/// As the header states: `act` and `arguments` readable for their lengths,
/// `out` room for `cap` bytes, `out_len` writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_report_v1(
    act: Str<'_>,
    arguments: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    abi::guarded(status::PANIC, || unsafe {
        acted(act, arguments, out, cap, out_len)
    })
}

/// [`xmip_report_v1`] within its guard.
unsafe fn acted(
    act: Str<'_>,
    arguments: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    let strings = [act, arguments];
    // SAFETY: the caller upholds the header's contract on both strings:
    // their bytes are the caller's, alive for the call, and not freed here.
    let Some([act, arguments]) = (unsafe { texts(strings) }) else {
        return status::MALFORMED;
    };

    // An open too long for `cap` is answered for its length and not
    // audited; the call that has room for it is (section 25).
    let room = if out.is_null() { 0 } else { cap };
    crate::reports::carried();
    let answered =
        report::act(act, arguments, room, &crate::ffi::audit::program).map_err(|unanswered| {
            match unanswered {
                Unanswered::Refused(refusal) => Refusal::Invalid(refusal),
                Unanswered::Failed(failure) => Refusal::io_said(failure),
            }
        });

    // SAFETY: `out` has room for `cap` bytes and `out_len` is writable, per
    // the contract; the text shape a refusal takes is the answer's too.
    unsafe { tell(answered, out, cap, out_len) }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn the_export_has_the_shape_the_binding_declares() {
        // A signature that drifted from xmip-core-abi's fails to compile here.
        let _: abi::operate::report::ReportFn = xmip_report_v1;
    }

    #[test]
    fn the_list_is_written_whole_once_its_length_is_asked() {
        let mut needed = 0usize;
        // An audit directory of the test's own, which holds no record.
        let unread = file::temporary::Folder::new("operate-report-list");
        let arguments =
            &serde_json::json!({ "directory": unread.display().to_string() }).to_string();
        // SAFETY: a null buffer of capacity 0 asks for the length only; both
        // strings are borrowed for the call.
        let code = unsafe {
            xmip_report_v1(
                Str::new("list"),
                Str::new(arguments),
                std::ptr::null_mut(),
                0,
                &raw mut needed,
            )
        };
        assert_eq!(code, status::OK);

        let mut buffer = vec![0u8; needed];
        // SAFETY: `buffer` has room for `needed` bytes.
        let code = unsafe {
            xmip_report_v1(
                Str::new("list"),
                Str::new(arguments),
                buffer.as_mut_ptr(),
                buffer.len(),
                &raw mut needed,
            )
        };
        assert_eq!((code, needed), (status::OK, buffer.len()));
        let said = String::from_utf8(buffer).expect("the list should be UTF-8");
        assert!(said.starts_with("{\"kinds\":["), "{said}");
        let list: serde_json::Value = serde_json::from_str(&said).expect("the list should be JSON");
        let named = |name: &str| {
            list["reports"]
                .as_array()
                .into_iter()
                .flatten()
                .find(|entry| entry["name"] == name)
                .cloned()
        };
        let regulation = named("Regulation").expect("the Regulation Report should be listed");
        assert_eq!(
            regulation["parameter"]["choices"],
            serde_json::json!(REGULATIONS),
            "every regulation a surface offers, each a module's, once"
        );
        let crossing =
            named(::report::firewall::NAME).expect("the Firewall & Proxy Report should be listed");
        assert!(crossing["parameter"].is_null(), "{said}");
        assert_eq!(crossing["available"], true, "{said}");
    }

    /// Every regulation, in the order every surface offers them, each in a
    /// module of its own (ADR-0072, amendment 2026-12-09).
    const REGULATIONS: [&str; 23] = [
        "GDPR",
        "PDL",
        "CLOUD Act",
        "e-Evidence",
        "Data Act",
        "AI Act",
        "FISA 702",
        "FISA",
        "Executive Order 12333",
        "National Security Letters",
        "Investigatory Powers Act",
        "National Intelligence Law",
        "Yarovaya Law",
        "Assistance and Access Act",
        "IT Act",
        "NIS2",
        "DORA",
        "eIDAS",
        "EHDS",
        "EUCI",
        "Säkerhetsskyddslagen",
        "KSF",
        "Bokföringslagen",
    ];

    #[test]
    fn an_act_that_is_none_is_invalid_and_a_string_not_utf8_malformed() {
        let mut room = vec![0u8; 256];
        let mut length = 0usize;
        // SAFETY: both strings are borrowed for the call and the room is ours.
        let code = unsafe {
            xmip_report_v1(
                Str::new("probe"),
                Str::empty(),
                room.as_mut_ptr(),
                room.len(),
                &raw mut length,
            )
        };
        assert_eq!(code, status::INVALID);
        let refused = String::from_utf8_lossy(&room[..length]).to_string();
        assert!(refused.starts_with("REFUSED: \"probe\""), "{refused}");

        let act = crate::ffi::text::unchecked(&[0xff, 0xfe]);
        // SAFETY: `act` points at its two bytes; the room is ours.
        let code = unsafe {
            xmip_report_v1(
                act,
                Str::empty(),
                room.as_mut_ptr(),
                room.len(),
                &raw mut length,
            )
        };
        assert_eq!(code, status::MALFORMED);
    }

    #[test]
    fn a_probe_asked_its_length_first_is_audited_once_by_the_call_that_receives_it() {
        let folder = file::temporary::Folder::new("operate-report-once");
        let configuration = folder.join("node.xmip");
        // The test cluster's first node, by place (ADR-0056, amendment
        // 2026-10-03), keeping Xmip Storage itself.
        let cluster = configure::fixture::test_cluster();
        let node = &cluster.node(0).name;
        std::fs::write(
            &configuration,
            format!(
                "roles = \"storage\"\n[service]\nname = \"xmip-{node}\"\n\
                 cluster_name = \"{}\"\nnode_name = \"{node}\"\n",
                cluster.name
            ),
        )
        .expect("the node's configuration should be written");
        let arguments = serde_json::json!({
            "report": "Regulation", "parameter": "GDPR",
            "configuration": configuration.display().to_string(), "program": "xmip",
            "directory": folder.display().to_string(),
        })
        .to_string();
        let mut needed = 0usize;
        // SAFETY: a null buffer of capacity 0 asks for the length only; both
        // strings are borrowed for the call.
        let code = unsafe {
            xmip_report_v1(
                Str::new("open"),
                Str::new(&arguments),
                std::ptr::null_mut(),
                0,
                &raw mut needed,
            )
        };
        assert_eq!(code, status::OK);
        // Room to spare: the second probe may take a millisecond longer.
        let mut buffer = vec![0u8; needed + 16];
        let mut written = 0usize;
        // SAFETY: `buffer` has room for its length.
        let code = unsafe {
            xmip_report_v1(
                Str::new("open"),
                Str::new(&arguments),
                buffer.as_mut_ptr(),
                buffer.len(),
                &raw mut written,
            )
        };
        assert_eq!(code, status::OK);
        let file = xaudit::audit_store::stated(Some(&*folder))
            .expect("the audit folder should state its file");
        let query = xaudit::audit_query::AuditQuery::from_pairs([("action", report::PROBED)])
            .expect("the probe query should read");
        let page = xaudit::audit_store::ask(&file, &query).expect("the audit should be asked");
        assert_eq!(
            page.matched, 1,
            "the length asked for is not a probe recorded"
        );
        assert!(written <= buffer.len());
    }

    #[test]
    fn a_configuration_that_cannot_be_read_fails_as_input_and_output() {
        let folder = file::temporary::Folder::new("operate-report-none");
        let missing = folder.join("node.xmip");
        // Each regulation is taken by its name, a space and all, before the
        // configuration is read: none is refused as no regulation.
        for regulation in REGULATIONS {
            let arguments = serde_json::json!({
                "report": "Regulation", "parameter": regulation,
                "configuration": missing.display().to_string(), "program": "xmip",
            })
            .to_string();
            let mut room = vec![0u8; 1024];
            let mut length = 0usize;
            // SAFETY: both strings are borrowed for the call and the room is
            // ours.
            let code = unsafe {
                xmip_report_v1(
                    Str::new("open"),
                    Str::new(&arguments),
                    room.as_mut_ptr(),
                    room.len(),
                    &raw mut length,
                )
            };
            let said = String::from_utf8_lossy(&room[..length]).to_string();
            assert_eq!(code, status::IO, "{regulation}: {said}");
            assert!(said.starts_with("FAILED: "), "{said}");
        }
    }

    /// The Reports reading a cluster's file whole (ADR-0072, amendment
    /// 2026-12-09), each a module this library lists among Xmip's own, are
    /// listed after the Firewall & Proxy Report and open through the export
    /// on the test cluster's file, for one of its nodes, each with a row at
    /// least.
    #[test]
    fn the_reports_reading_a_cluster_s_file_whole_open_through_the_export() {
        let folder = file::temporary::Folder::new("operate-report-whole");
        let arguments =
            &serde_json::json!({ "directory": folder.display().to_string() }).to_string();
        let mut room = vec![0u8; 1 << 20];
        let mut length = 0usize;
        // SAFETY: both strings are borrowed for the call and the room is ours.
        let code = unsafe {
            xmip_report_v1(
                Str::new("list"),
                Str::new(arguments),
                room.as_mut_ptr(),
                room.len(),
                &raw mut length,
            )
        };
        assert_eq!(code, status::OK);
        let list: serde_json::Value = serde_json::from_slice(&room[..length]).expect("JSON");
        let names: Vec<&str> = list["reports"]
            .as_array()
            .into_iter()
            .flatten()
            .filter_map(|entry| entry["name"].as_str())
            .collect();
        let firewall = names.iter().position(|name| *name == "Firewall & Proxy");
        let at = firewall.expect("the Firewall & Proxy Report is listed");
        assert_eq!(
            names[at..at + 4],
            ["Firewall & Proxy", "Security", "Resilience", "Dependency"]
        );
        let cluster = configure::fixture::test_cluster();
        for name in ["Security", "Resilience", "Dependency"] {
            let arguments = serde_json::json!({
                "report": name, "configuration": cluster.path.display().to_string(),
                "node": cluster.node(0).name, "program": "xmip",
                "directory": folder.display().to_string(),
            })
            .to_string();
            let mut room = vec![0u8; 1 << 20];
            let mut length = 0usize;
            // SAFETY: both strings are borrowed for the call and the room is
            // ours.
            let code = unsafe {
                xmip_report_v1(
                    Str::new("open"),
                    Str::new(&arguments),
                    room.as_mut_ptr(),
                    room.len(),
                    &raw mut length,
                )
            };
            let said = String::from_utf8_lossy(&room[..length]).to_string();
            assert_eq!(code, status::OK, "{name}: {said}");
            let opened: serde_json::Value = serde_json::from_str(&said).expect("JSON");
            assert!(
                opened["rows"]
                    .as_array()
                    .is_some_and(|rows| !rows.is_empty()),
                "{name}: {said}"
            );
        }
    }
}
