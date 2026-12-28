//! `xmip_operate.h` section 27: a configuration document read, written, one
//! key of it set and kept whole (ADR-0031, amendment 2026-11-17). The exports only:
//! what each does is `crate::document`'s, over `configure::document`. A
//! remote build carries them, so the phone reads its document too.
//!
//! In `ffi/`, the one folder of this crate that may hold unsafe code
//! (ADR-0050, amendment 2026-11-16).
#![expect(
    unsafe_code,
    reason = "each export reads the text a surface handed over and writes its answer where it \
              was told"
)]

use core::ffi::c_void;

use abi::ffi::{Slice, Str, status};
use abi::operate::document::KeepAllowedFn;

use crate::document;
use crate::ffi::text::{answer, scope_text, slice_bytes, tell};

/// `xmip_document_read_v1`: [`document::read`].
///
/// # Safety
/// As the header states: both texts readable, `out` room for `cap` bytes,
/// `out_len` writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_document_read_v1(
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller upholds the header's contract, passed on whole.
    unsafe {
        answer(input, argument, out, cap, out_len, |text, _| {
            document::read(text)
        })
    }
}

/// `xmip_document_write_v1`: [`document::write`].
///
/// # Safety
/// As [`xmip_document_read_v1`].
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_document_write_v1(
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller upholds the header's contract, passed on whole.
    unsafe {
        answer(input, argument, out, cap, out_len, |json, _| {
            document::write(json)
        })
    }
}

/// `xmip_document_set_v1`: [`document::set`].
///
/// # Safety
/// As [`xmip_document_read_v1`].
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_document_set_v1(
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller upholds the header's contract, passed on whole.
    unsafe {
        answer(input, argument, out, cap, out_len, |text, edit| {
            document::set(text, edit)
        })
    }
}

/// `xmip_document_keep_v1`: [`document::keep`].
///
/// # Safety
/// As the header states: `path` and `bytes` readable for the call,
/// `allowed` null or callable with `context` for the call, `out` room for
/// `cap` bytes, `out_len` writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_document_keep_v1(
    path: Str<'_>,
    bytes: Slice<'_>,
    allowed: Option<KeepAllowedFn>,
    context: *mut c_void,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        // SAFETY: the caller lends both for the call.
        let path = unsafe { scope_text(path) };
        // SAFETY: `bytes` is readable per the contract.
        let bytes = unsafe { slice_bytes(bytes) };
        let Some(path) = path else {
            return status::MALFORMED;
        };
        let still = || {
            // SAFETY: the caller's own callback and context, on its own
            // thread, within the call.
            allowed.is_none_or(|allowed| unsafe { allowed(context) } != 0)
        };
        let kept = document::keep(path, bytes, still).map(|()| String::new());
        // SAFETY: `out` has room for `cap` bytes and `out_len` is writable,
        // per the contract.
        unsafe { tell(kept, out, cap, out_len) }
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn every_export_has_the_shape_the_binding_declares() {
        let _: abi::operate::document::DocumentFn = xmip_document_read_v1;
        let _: abi::operate::document::DocumentFn = xmip_document_write_v1;
        let _: abi::operate::document::DocumentFn = xmip_document_set_v1;
        let _: abi::operate::document::DocumentKeepFn = xmip_document_keep_v1;
    }

    fn called(
        export: abi::operate::document::DocumentFn,
        input: &str,
        argument: &str,
    ) -> (i32, String) {
        let mut out = vec![0_u8; 1024];
        let mut len = 0_usize;

        // SAFETY: two borrowed strings, a buffer of its stated room and a
        // writable length, as the header requires.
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

    /// A callback that counts what it is asked in its context, and says yes
    /// the first time alone.
    unsafe extern "C" fn once(context: *mut c_void) -> i32 {
        // SAFETY: the test's own counter, alive for the call.
        let asked = unsafe { &mut *context.cast::<i32>() };
        *asked += 1;
        i32::from(*asked == 1)
    }

    #[test]
    fn a_file_is_kept_whole_and_a_no_or_a_failure_leaves_it_with_a_status_of_its_own() {
        let folder = file::temporary::Folder::new("operate-document-keep");
        let path = folder.join("cluster.xmip");
        let mut asked = 0_i32;
        let mut keep = |path: &std::path::Path, bytes: &[u8]| {
            let mut out = vec![0; 4096];
            let mut len = 0;
            let path = path.display().to_string();
            // SAFETY: every pointer is this frame's own, alive for the call.
            let code = unsafe {
                xmip_document_keep_v1(
                    Str::new(&path),
                    Slice::new(bytes),
                    Some(once),
                    (&raw mut asked).cast(),
                    out.as_mut_ptr(),
                    out.len(),
                    &raw mut len,
                )
            };
            out.truncate(len);
            (code, String::from_utf8(out).expect("UTF-8"))
        };
        assert_eq!(keep(&path, b"first"), (status::OK, String::new()));
        let (code, refusal) = keep(&path, b"second");
        assert_eq!(code, status::AUTH, "{refusal}");
        assert!(refusal.contains("no longer allowed"), "{refusal}");
        let (code, refusal) = keep(&path.join("inside"), b"third");
        assert_eq!(code, status::IO, "{refusal}");
        assert_eq!(asked, 2, "asked once each time the bytes were written");
        assert_eq!(std::fs::read(&path).expect("reads"), b"first");
        let left = std::fs::read_dir(&*folder).expect("lists").count();
        assert_eq!(left, 1, "nothing beside it");
    }

    #[test]
    fn a_document_crosses_as_json_and_back_and_a_refusal_is_malformed() {
        let (code, json) = called(xmip_document_read_v1, "[a]\nb = 1\n", "");
        assert_eq!((code, json.as_str()), (status::OK, r#"{"a":{"b":1}}"#));

        let (code, text) = called(xmip_document_write_v1, &json, "");
        assert_eq!((code, text.as_str()), (status::OK, "[a]\nb = 1\n"));

        let (code, text) = called(
            xmip_document_set_v1,
            "[a]\nb = 1\n",
            r#"{"table":["a"],"key":"b","value":2}"#,
        );
        assert_eq!((code, text.as_str()), (status::OK, "[a]\nb = 2\n"));

        let (code, refusal) = called(xmip_document_read_v1, "[a", "");
        assert_eq!(code, status::MALFORMED);
        assert!(refusal.starts_with(configure::PARSE_FAILED), "{refusal}");
    }
}
