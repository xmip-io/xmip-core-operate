//! `xmip_operate.h` section 9: a program's audit record, forwarded.
//!
//! Every Xmip program audits through `xmip-core-audit` (ADR-0062). A .NET
//! program and PowerShell cannot link it, so this library — the one they
//! already load for section 7 — forwards `xmip_audit_v1` to
//! `audit::program_audit::ProgramAudit` and nothing else: the record, its
//! policy and the fallback to the operating system's log are the
//! capability's. The header's phase and severity integers are read by
//! `crate::wire`, with every other enum that crosses the header.
//!
//! This library is the program a .NET program and PowerShell audit through,
//! so it hands audit what a program hands it as it starts ([`program`]):
//! `xmip-core-audit-file`'s sink, and this platform's operating system's
//! log, the Windows Event Log or the local syslog, once (ADR-0062,
//! amendment 2026-11-16). Every export that audits makes its audit there,
//! and a .NET program reaches the operating system's log through
//! `xmip_audit_v1` alone, never a writer of its own.
//!
//! `xmip_audit_read_v1` reads the records back for every surface through the
//! capability's one reader and one query (`audit_store`, `audit_query`) and
//! answers the header's JSON (ADR-0062, amendment 2026-09-29) — with each
//! writer's audit chain walked and said where the query asks `verify`
//! (ADR-0070 clause 5), and apart from them each fragment of the file no
//! write finished (`audit_fragment`).
//!
//! In `ffi/`, the one folder of this crate that may hold unsafe code
//! (ADR-0050, amendment 2026-11-16): a surface hands over where to write.
#![expect(
    unsafe_code,
    reason = "each export reads the texts a surface handed over and writes the audit's answer \
              where it was told"
)]

use std::collections::BTreeMap;
use std::path::Path;
use std::sync::Once;

use abi::ffi::{Str, status};
use abi::operate::audit::kept;
use audit_file::FileSink;
use serde_json::{Value, json};
use xaudit::audit_chain::Verdict;
use xaudit::audit_entry::AuditEntry;
use xaudit::audit_fragment::Fragment;
use xaudit::audit_query::AuditGroup;
use xaudit::emit::AuditOutcome;
use xaudit::program_audit::ProgramAudit;

use crate::Refusal;
use crate::audit_read::{self, Unread};
use crate::ffi::rule::refuse;
use crate::ffi::text::{items, object, scope_text, tell, texts};
use crate::wire::{from_wire_phase, from_wire_severity};

/// The audit of `program` in this library's process: its records kept by
/// the file sink in the directory `stated` decides by the audit
/// capability's rule, and, for when it cannot persist, this platform's
/// operating system's log, handed to audit the first time.
pub(crate) fn program(program: &str, stated: Option<&Path>) -> ProgramAudit {
    static HANDED: Once = Once::new();
    HANDED.call_once(|| {
        #[cfg(windows)]
        xaudit::operating_system_log::hand(audit_windows_event_log::WindowsEventLog);
        #[cfg(unix)]
        xaudit::operating_system_log::hand(audit_syslog::Syslog);
    });
    ProgramAudit::new(program, FileSink::stated(stated))
}

/// `audit::program_audit::ProgramAudit::record`, forwarded.
///
/// # Safety
/// Every `Str` points at its stated length of readable bytes; `properties`
/// at `properties_len` of them; `out_kept` and `said_len` are writable;
/// `said` has room for `said_cap` bytes.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_audit_v1(
    program: Str<'_>,
    directory: Str<'_>,
    action: Str<'_>,
    phase: i32,
    severity: i32,
    message: Str<'_>,
    properties: *const Str<'_>,
    properties_len: usize,
    out_kept: *mut i32,
    said: *mut u8,
    said_cap: usize,
    said_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    abi::guarded(status::PANIC, || unsafe {
        audited(
            program,
            directory,
            action,
            phase,
            severity,
            message,
            properties,
            properties_len,
            out_kept,
            said,
            said_cap,
            said_len,
        )
    })
}

/// [`xmip_audit_v1`] within its guard.
#[expect(clippy::too_many_arguments, reason = "the export's own parameters")]
unsafe fn audited(
    program: Str<'_>,
    directory: Str<'_>,
    action: Str<'_>,
    phase: i32,
    severity: i32,
    message: Str<'_>,
    properties: *const Str<'_>,
    properties_len: usize,
    out_kept: *mut i32,
    said: *mut u8,
    said_cap: usize,
    said_len: *mut usize,
) -> i32 {
    // SAFETY: said_len is writable per the contract.
    unsafe { *said_len = 0 };

    let (Some(phase), Some(severity)) = (from_wire_phase(phase), from_wire_severity(severity))
    else {
        return status::INVALID;
    };

    if !properties_len.is_multiple_of(2) || (properties.is_null() && properties_len > 0) {
        return status::INVALID;
    }

    let strings = [program, directory, action, message];
    // SAFETY: the caller upholds the header's contract on every string.
    let Some([program, directory, action, message]) = (unsafe { texts(strings) }) else {
        return status::MALFORMED;
    };

    // SAFETY: `properties` holds `properties_len` strings per the contract.
    let Some(properties) =
        (unsafe { pairs::<BTreeMap<String, String>>(properties, properties_len) })
    else {
        return status::MALFORMED;
    };

    let stated = (!directory.is_empty()).then(|| Path::new(directory));
    let said_message = (!message.is_empty()).then_some(message);
    let outcome =
        self::program(program, stated).record(action, phase, severity, said_message, properties);

    let (kept_as, sentence) = match outcome {
        Ok(AuditOutcome::Suppressed) => (kept::SUPPRESSED, None),
        Ok(AuditOutcome::Persisted) => (kept::PERSISTED, None),
        Ok(AuditOutcome::OperatingSystem { log, reason }) => {
            (kept::OPERATING_SYSTEM, Some(format!("{log}: {reason}")))
        }
        Err(error) => {
            let refusal = Refusal::io_said(error.to_string());
            // SAFETY: `said` has room for `said_cap` bytes and `said_len`
            // is writable per the contract.
            return unsafe { tell(Err(refusal), said, said_cap, said_len) };
        }
    };
    // SAFETY: `out_kept` is writable per the contract.
    unsafe { *out_kept = kept_as };
    if let Some(sentence) = sentence {
        // SAFETY: `said` has room for `said_cap` bytes and `said_len` is
        // writable per the contract.
        unsafe { refuse(&sentence, said, said_cap, said_len) };
    }

    status::OK
}

/// `xmip_audit_read_v1`: `crate::audit_read::read`, the capability's one
/// reader, as the header's JSON.
///
/// # Safety
/// As the header states: `directory` readable for its length, `query`
/// holding `query_len` strings, `out` room for `cap` bytes, `out_len`
/// writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_audit_read_v1(
    directory: Str<'_>,
    query: *const Str<'_>,
    query_len: usize,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    abi::guarded(status::PANIC, || unsafe {
        audit_read(directory, query, query_len, out, cap, out_len)
    })
}

/// [`xmip_audit_read_v1`] within its guard.
unsafe fn audit_read(
    directory: Str<'_>,
    query: *const Str<'_>,
    query_len: usize,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    let answered = if !query_len.is_multiple_of(2) || (query.is_null() && query_len > 0) {
        Err(Refusal::from(
            "REFUSED: an audit query is keys and values, so its length is even.",
        ))
    } else {
        // SAFETY: the caller upholds the header's contract on `directory`.
        let directory = unsafe { scope_text(directory) };
        // SAFETY: the caller upholds the header's contract on every string
        // of `query`.
        let query = unsafe { pairs::<Vec<(String, String)>>(query, query_len) };
        match (directory, query) {
            (Some(directory), Some(query)) => answer(directory, &query),
            _ => return status::MALFORMED,
        }
    };

    // SAFETY: `out` has room for `cap` bytes and `out_len` is writable.
    unsafe { tell(answered, out, cap, out_len) }
}

/// The read as the header's JSON, or the refusal it ends in: a query it
/// does not take `XMIP_E_INVALID`, a file it could not read `XMIP_E_IO`.
/// The read is `crate::audit_read::read`'s, the one the command line calls;
/// this writes it as the header's JSON.
fn answer(directory: &str, query: &[(String, String)]) -> Result<String, Refusal> {
    let stated = (!directory.is_empty()).then(|| Path::new(directory));
    let page = audit_read::read(stated, query).map_err(|unread| match unread {
        Unread::Refused(refusal) => Refusal::Invalid(refusal),
        Unread::Io(failure) => Refusal::io_said(failure),
    })?;
    let answer = object([
        ("file", json!(page.file)),
        ("read", json!(page.read)),
        ("matched", json!(page.matched)),
        ("offset", json!(page.offset)),
        ("limit", json!(page.limit)),
        ("records", page.records.iter().map(record).collect()),
        ("groups", page.groups.iter().map(group).collect()),
        ("actions", json!(page.actions)),
        ("chains", page.chains.iter().map(chain).collect()),
        ("fragments", page.fragments.iter().map(fragment).collect()),
        ("columns", json!(page.columns)),
        ("severities", json!(page.severities)),
    ]);

    Ok(answer.to_string())
}

fn record(entry: &AuditEntry) -> Value {
    let mut said = json!({
        "audit_id": entry.audit_id, "at": entry.at, "program": entry.program,
        "host": entry.host, "process": entry.process, "action": entry.action,
        "phase": entry.phase, "severity": entry.severity, "summary": entry.summary(),
        "scope": entry.scope, "properties": entry.properties,
    });
    for (key, value) in [
        ("location", entry.location.as_deref()),
        ("node", entry.node()),
        ("cluster", entry.cluster()),
        ("message", entry.message.as_deref()),
    ] {
        if let Some(value) = value {
            said[key] = Value::String(value.to_string());
        }
    }
    said
}

/// A writer's audit chain as a verification found it (ADR-0070 clause 5):
/// whose, how many records, whether whole, and the verdict in words.
fn chain(verdict: &Verdict) -> Value {
    json!({
        "writer": verdict.writer, "records": verdict.records, "whole": verdict.whole(),
        "said": verdict.said(),
    })
}

/// Bytes of the file a verification found no whole record in: where, how
/// many, whether sealed by a later append, and what they are in words.
fn fragment(fragment: &Fragment) -> Value {
    json!({
        "offset": fragment.offset, "length": fragment.length, "sealed": fragment.sealed,
        "said": fragment.said(),
    })
}

fn group(group: &AuditGroup) -> Value {
    json!({
        "kind": group.kind, "who": group.who, "count": group.count,
        "warnings": group.warnings, "errors": group.errors, "latest": group.latest,
    })
}

/// The header's key-then-value strings, in order, gathered into whatever the
/// caller keeps them in — a map here, a list for section 13 — or `None` when
/// one is not UTF-8.
///
/// # Safety
/// `properties` holds `len` readable strings, or `len` is 0.
pub(crate) unsafe fn pairs<Kept: FromIterator<(String, String)>>(
    properties: *const Str<'_>,
    len: usize,
) -> Option<Kept> {
    // SAFETY: per the contract above.
    let strings = unsafe { items(&properties, len) };

    strings
        .as_chunks::<2>()
        .0
        .iter()
        .map(|pair| {
            // SAFETY: each string points at its stated length of readable bytes.
            let [key, value] = unsafe { texts(*pair) }?;
            Some((key.to_string(), value.to_string()))
        })
        .collect()
}

#[cfg(test)]
mod tests {
    use super::*;
    use abi::operate::audit::{phase, severity};
    use std::fs;

    fn call(directory: &str, phase: i32, properties: &[Str<'_>]) -> (i32, i32, String) {
        let mut kept = -1;
        let mut said = [0u8; 1024];
        let mut said_len = 0usize;

        // SAFETY: every pointer is to a live local of the stated size.
        let code = unsafe {
            xmip_audit_v1(
                Str::new("xmip-core-runtime tests"),
                Str::new(directory),
                Str::new("probe"),
                phase,
                severity::INFORMATION,
                Str::new("written by the runtime's own test"),
                properties.as_ptr(),
                properties.len(),
                &raw mut kept,
                said.as_mut_ptr(),
                said.len(),
                &raw mut said_len,
            )
        };
        let text = String::from_utf8_lossy(&said[..said_len.min(said.len())]).into_owned();

        (code, kept, text)
    }

    #[test]
    fn the_export_has_the_shape_the_binding_declares() {
        let _: abi::operate::audit::AuditFn = xmip_audit_v1;
        let _: abi::operate::audit::AuditReadFn = xmip_audit_read_v1;
    }

    fn read(directory: &str, query: &[&str]) -> (i32, String) {
        let query: Vec<Str<'_>> = query.iter().map(|text| Str::new(text)).collect();
        let mut out = vec![0u8; 64 * 1024];
        let mut length = 0usize;

        // SAFETY: every string is alive for the call; the buffer has room.
        let code = unsafe {
            xmip_audit_read_v1(
                Str::new(directory),
                query.as_ptr(),
                query.len(),
                out.as_mut_ptr(),
                out.len(),
                &raw mut length,
            )
        };
        (code, String::from_utf8_lossy(&out[..length]).into_owned())
    }

    #[test]
    fn a_record_written_across_the_boundary_is_read_back_across_it() {
        let directory = file::temporary::Folder::new("operate-audit-read");
        let place = directory.to_string_lossy().into_owned();
        let pair = [Str::new("url"), Str::new("http://127.0.0.1:5087")];
        assert_eq!(call(&place, phase::FAILURE, &pair).0, status::OK);

        let (code, text) = read(&place, &["severity", "Information", "sort", "program"]);

        assert_eq!(code, status::OK, "{text}");
        let answer: Value = serde_json::from_str(&text).expect("a read should answer JSON");
        assert_eq!(answer["read"], 1, "{text}");
        assert_eq!(answer["matched"], 1);
        let record = &answer["records"][0];
        assert_eq!(record["program"], "xmip-core-runtime tests");
        assert_eq!(record["phase"], "Failure");
        assert_eq!(record["properties"]["url"], "http://127.0.0.1:5087");
        assert!(record.get("location").is_none(), "declared none: {record}");
        assert_eq!(answer["groups"][0]["kind"], "host");
        assert_eq!(answer["actions"][0], "probe");
        assert_eq!(answer["columns"][0], "at");
        assert_eq!(answer["severities"][2], "Error");
        assert_eq!(answer["chains"], json!([]), "verify was not asked");

        let (code, text) = read(&place, &["verify", "yes"]);
        assert_eq!(code, status::OK, "{text}");
        let answer: Value =
            serde_json::from_str(&text).expect("a verified read should answer JSON");
        let chain = &answer["chains"][0];
        assert_eq!(chain["writer"], "xmip-core-runtime tests", "{text}");
        assert_eq!(
            (chain["records"].clone(), chain["whole"].clone()),
            (json!(1), json!(true))
        );
        assert!(
            chain["said"]
                .as_str()
                .expect("a chain should be said in words")
                .starts_with("OK: ")
        );
        assert_eq!(answer["fragments"], json!([]), "every write finished");

        // A write left unfinished is said apart from the chain, which stays whole.
        let file = directory.join("audit.toml");
        let mut bytes = fs::read(&file).expect("the audit file should read");
        bytes.extend_from_slice(b"[[record]]\naudit_id = \"0");
        fs::write(&file, bytes).expect("the audit file should take an unfinished write");
        let (_, text) = read(&place, &["verify", "yes"]);
        let answer: Value =
            serde_json::from_str(&text).expect("a read past a fragment should answer JSON");
        assert_eq!(answer["chains"][0]["whole"], json!(true), "{text}");
        let open = &answer["fragments"][0];
        assert_eq!(open["sealed"], json!(false), "{text}");
        assert!(
            open["said"]
                .as_str()
                .expect("a fragment should be said in words")
                .starts_with("UNFINISHED: ")
        );
    }

    #[test]
    fn a_query_it_does_not_take_is_refused_in_its_words() {
        let (code, refusal) = read("", &["color", "red"]);
        assert_eq!(code, status::INVALID);
        assert!(refusal.starts_with("REFUSED: "), "{refusal}");

        assert_eq!(read("", &["pattern"]).0, status::INVALID, "an odd query");
    }

    #[test]
    fn a_record_reaches_the_directory_the_caller_was_told() {
        let directory = file::temporary::Folder::new("operate-audit");
        let pair = [Str::new("url"), Str::new("http://127.0.0.1:5087")];

        let (code, kept_as, said) = call(&directory.to_string_lossy(), phase::BEGIN, &pair);

        assert_eq!(code, status::OK, "{said}");
        assert_eq!(kept_as, kept::PERSISTED);
        assert!(said.is_empty(), "{said}");
        let text = fs::read_to_string(directory.join(xaudit::audit_store::FILE_NAME))
            .expect("the audit file should read");
        assert!(
            text.contains("program = \"xmip-core-runtime tests\""),
            "{text}"
        );
        assert!(
            text.contains("\"url\" = \"http://127.0.0.1:5087\""),
            "{text}"
        );
    }

    #[test]
    fn a_phase_the_header_does_not_define_or_an_odd_list_is_invalid() {
        assert_eq!(call("", 9, &[]).0, status::INVALID);
        assert_eq!(
            call("", phase::BEGIN, &[Str::new("key")]).0,
            status::INVALID
        );
    }
}
