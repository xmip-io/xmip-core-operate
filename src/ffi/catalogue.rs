//! `xmip_operate.h` section 12: the technologies this runtime carries and the
//! settings each declares (ADR-0064, amendment 2026-09-26). The export only —
//! what it answers is `runtime::catalogue`'s, and each declaration is its
//! technology's own: every technology's, gathered and carried once in the
//! process (`crate::catalogue`, amendment 2026-11-26), beside what a node
//! here loaded.
//!
//! In `ffi/`, the one folder of this crate that may hold unsafe code
//! (ADR-0050, amendment 2026-11-16): it reads the name a surface handed over
//! and writes its answer where it was told.
#![expect(
    unsafe_code,
    reason = "the export reads the name a surface handed over and writes its answer where it \
              was told"
)]

use abi::ffi::{Str, status};

use crate::Refusal;
use crate::ffi::text::{scope_text, tell};
use runtime::catalogue;

/// `xmip_technology_catalogue_v1`: [`catalogue::catalogue`];
/// `XMIP_E_INVALID` with the refusal for a name no technology carried has.
///
/// # Safety
/// As the header states: `technology` readable for its length, `out` room
/// for `cap` bytes, `out_len` writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_technology_catalogue_v1(
    technology: Str,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        // SAFETY: the caller upholds the header's contract on `technology`:
        // its bytes are the caller's, alive for the call, and not freed here.
        let Some(technology) = (unsafe { scope_text(&technology) }) else {
            return status::MALFORMED;
        };

        crate::catalogue::carried();
        let answered = catalogue::catalogue(technology).map_err(Refusal::Invalid);
        // SAFETY: `out` has room for `cap` bytes and `out_len` is writable,
        // per the contract.
        unsafe { tell(answered, out, cap, out_len) }
    })
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::ffi::text::borrow;

    #[test]
    fn the_export_has_the_shape_the_binding_declares() {
        // A signature that drifted from xmip-core-abi's fails to compile here,
        // and the language server calls through that same declaration.
        let _: abi::operate::catalogue::CatalogueFn = xmip_technology_catalogue_v1;
    }

    #[test]
    fn the_catalogue_is_written_whole_and_an_unknown_name_is_refused() {
        let said = String::from_utf8(whole()).expect("the catalogue should be UTF-8");
        assert!(said.starts_with("{\"technologies\":["), "{said}");

        let name = "xmip-core-transport-nowhere";
        let mut refusal = vec![0u8; 256];
        let mut needed = 0usize;
        // SAFETY: `refusal` has room for 256 bytes.
        let code = unsafe {
            xmip_technology_catalogue_v1(
                borrow(name),
                refusal.as_mut_ptr(),
                refusal.len(),
                &raw mut needed,
            )
        };
        assert_eq!(code, status::INVALID);
        assert!(String::from_utf8_lossy(&refusal[..needed]).contains(name));
    }

    /// The whole catalogue as a surface asks it: its length, then itself.
    fn whole() -> Vec<u8> {
        let every = Str {
            ptr: std::ptr::null(),
            len: 0,
        };
        let mut needed = 0usize;
        // SAFETY: a null buffer of capacity 0 asks for the length only.
        let code = unsafe {
            xmip_technology_catalogue_v1(every, std::ptr::null_mut(), 0, &raw mut needed)
        };
        assert_eq!(code, status::OK);
        let mut buffer = vec![0u8; needed];
        // SAFETY: `buffer` has room for `needed` bytes.
        let code = unsafe {
            xmip_technology_catalogue_v1(every, buffer.as_mut_ptr(), buffer.len(), &raw mut needed)
        };
        assert_eq!(code, status::OK);
        buffer
    }

    #[test]
    fn every_technology_gathered_is_answered_though_no_node_here_loaded_it() {
        let whole: serde_json::Value =
            serde_json::from_slice(&whole()).expect("the catalogue should be JSON");
        // The side a technology's setting applies on, as the catalogue says it.
        let applies = |technology: &str, setting: &str| {
            whole["technologies"]
                .as_array()
                .into_iter()
                .flatten()
                .find(|carried| carried["technology"] == technology)
                .and_then(|carried| carried["settings"].as_array())
                .into_iter()
                .flatten()
                .find(|declared| declared["name"] == setting)
                .map(|declared| declared["applies"].clone())
        };

        assert_eq!(
            applies("xmip-core-transport-aws-s3", "access_key_id"),
            Some(serde_json::json!("both")),
            "{whole}"
        );
        assert_eq!(
            applies("xmip-core-transport-file", "name"),
            Some(serde_json::json!("send")),
            "{whole}"
        );
    }
}
