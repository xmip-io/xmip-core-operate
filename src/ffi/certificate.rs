//! `xmip_operate.h` section 19: a person's certificate (ADR-0034,
//! amendment 2026-10-15). An operator's request made — a fresh key and the
//! request naming the person, written into a folder as private files,
//! `provision::operator::request_into`, which the phone's build carries
//! too — the chain and anchors a surface keeps, written whole
//! (`provision::operator::keep`), every build too — its two halves around a
//! keeper's signature
//! for a key that never leaves its platform's keeper
//! (`provision::operator::information` and `assemble`, every build too) —
//! and, on a node's build, one signed by the
//! authority `[provision.operator]` names (`runtime::operator_certificate`).
//! Forwarders only: the rules are the capability's.
#![expect(
    unsafe_code,
    reason = "each export reads the texts and bytes a surface handed over and writes its answer \
              where it was told"
)]

use std::path::Path;

use abi::ffi::{Slice, Str, status};
use serde_json::json;

use crate::Refusal;
use crate::ffi::rule::hand;
use crate::ffi::text::{answer, scope_text, slice_bytes, tell};

/// A fresh P-256 key and an operator's request for `person`, written into
/// the folder `folder` as private files, `provision::operator::request_into`:
/// the key never crosses this boundary. The answer is one JSON document
/// `{"key","request"}`, the two files' paths; `XMIP_E_INVALID` with the
/// refusal where `person` is not a person's name or a file is there already.
///
/// # Safety
/// `person` and `folder` point at their stated lengths of readable bytes;
/// `out` has room for `cap` bytes and `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_operator_request_v1(
    person: Str<'_>,
    folder: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    let requested = |person: &str, folder: &str| -> Result<String, Refusal> {
        let written = provision::operator::request_into(person, Path::new(folder))
            .map_err(|refused| Refusal::Invalid(refused.message))?;
        Ok(json!({
            "key": written.key.display().to_string(),
            "request": written.request.display().to_string(),
        })
        .to_string())
    };
    // SAFETY: the caller's contract is this export's, passed on whole.
    unsafe { answer(person, folder, out, cap, out_len, requested) }
}

/// The text `text` — a chain the authority signed, or the anchors a surface
/// trusts, PEM — kept whole at the file `path`, `provision::operator::keep`:
/// written beside it and synced, then, where `replace` is non-zero, renamed
/// over what was there; where it is zero, never over a file already there.
/// An empty answer where kept; `XMIP_E_INVALID` with the refusal where not.
///
/// # Safety
/// Both strings point at their stated lengths of readable bytes; `out` has
/// room for `cap` bytes and `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_operator_keep_v1(
    path: Str<'_>,
    text: Str<'_>,
    replace: u8,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    let kept = |path: &str, text: &str| -> Result<String, Refusal> {
        provision::operator::keep(Path::new(path), text, replace != 0)
            .map_err(|refused| Refusal::Invalid(refused.message))?;
        Ok(String::new())
    };
    // SAFETY: the caller's contract is this export's, passed on whole.
    unsafe { answer(path, text, out, cap, out_len, kept) }
}

/// What an operator's request for `person` signs over the P-256 key
/// `public_key` — `SubjectPublicKeyInfo` DER or the uncompressed point, as
/// a keeper hands it — DER, `provision::operator::information`; the keeper
/// signs these bytes and `xmip_operator_assemble_v1` makes the request.
/// `XMIP_E_INVALID` with the refusal.
///
/// # Safety
/// `person` and `public_key` point at their stated lengths of readable
/// bytes; `out` has room for `cap` bytes and `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_operator_information_v1(
    person: Str<'_>,
    public_key: Slice<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        // SAFETY: the caller upholds the header's contract on `person`.
        let Some(person) = (unsafe { scope_text(person) }) else {
            return status::MALFORMED;
        };
        // SAFETY: and on `public_key`.
        let public_key = unsafe { slice_bytes(public_key) };
        match provision::operator::information(person, public_key) {
            Ok(information) => {
                // SAFETY: `out` has room for `cap` bytes and `out_len` is
                // writable.
                unsafe { hand(&information, out, cap, out_len) };
                status::OK
            }
            Err(refused) => {
                let refusal = Refusal::Invalid(refused.message);
                // SAFETY: as above.
                unsafe { tell(Err(refusal), out, cap, out_len) }
            }
        }
    })
}

/// The request, `CERTIFICATE REQUEST` PEM, that `information` and the
/// keeper's `signature` over it make, its signature verified under the key
/// the information holds, `provision::operator::assemble`;
/// `XMIP_E_INVALID` with the refusal.
///
/// # Safety
/// Both slices point at their stated lengths of readable bytes; `out` has
/// room for `cap` bytes and `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_operator_assemble_v1(
    information: Slice<'_>,
    signature: Slice<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        // SAFETY: the caller upholds the header's contract on `information`.
        let information = unsafe { slice_bytes(information) };
        // SAFETY: and on `signature`.
        let signature = unsafe { slice_bytes(signature) };
        let assembled = provision::operator::assemble(information, signature)
            .map_err(|refused| Refusal::Invalid(refused.message));
        // SAFETY: `out` has room for `cap` bytes and `out_len` is writable.
        unsafe { tell(assembled, out, cap, out_len) }
    })
}

/// The chain, PEM, for the operator's request `request`, PEM, signed by the
/// authority the node configuration at `configuration` names in
/// `[provision.operator]`; `XMIP_E_INVALID` with the refusal.
///
/// # Safety
/// Both strings point at their stated lengths of readable bytes; `out` has
/// room for `cap` bytes and `out_len` is writable.
#[cfg(feature = "node")]
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_operator_sign_v1(
    configuration: Str<'_>,
    request: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    let signed = |configuration: &str, request: &str| -> Result<String, Refusal> {
        Ok(runtime::operator_certificate::sign(
            Path::new(configuration),
            request,
        )?)
    };
    // SAFETY: the caller's contract is this export's, passed on whole.
    unsafe { answer(configuration, request, out, cap, out_len, signed) }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn answered(call: impl Fn(*mut u8, usize, *mut usize) -> i32) -> (i32, String) {
        let (code, said) = bytes(call);
        (code, String::from_utf8_lossy_owned(said))
    }

    fn bytes(call: impl Fn(*mut u8, usize, *mut usize) -> i32) -> (i32, Vec<u8>) {
        let mut room = vec![0u8; 8192];
        let mut length = 0usize;
        let code = call(room.as_mut_ptr(), room.len(), &raw mut length);
        room.truncate(length);
        (code, room)
    }

    #[test]
    fn a_request_is_written_for_a_person_and_a_distinguished_name_is_refused() {
        let base = file::temporary::Folder::new("operate-ffi-request");
        let folder = base.join("phone").display().to_string();
        // SAFETY: every pointer is to live, writable storage of its size.
        let (code, text) = answered(|out, cap, len| unsafe {
            xmip_operator_request_v1(
                Str::new("alice@example.org"),
                Str::new(&folder),
                out,
                cap,
                len,
            )
        });
        assert_eq!(code, status::OK, "{text}");
        let made: serde_json::Value =
            serde_json::from_str(&text).expect("a request should answer JSON");
        let key = std::fs::read_to_string(
            made["key"]
                .as_str()
                .expect("the answer should name the key"),
        )
        .expect("the key should be written");
        assert!(key.contains("PRIVATE KEY"));
        assert!(!text.contains("PRIVATE KEY"), "the key never crosses");
        let request = made["request"]
            .as_str()
            .expect("the answer should name the request");
        let request = std::fs::read_to_string(request).expect("the request should be written");
        assert!(request.contains("CERTIFICATE REQUEST"));

        // SAFETY: as above.
        let (code, text) = answered(|out, cap, len| unsafe {
            xmip_operator_request_v1(
                Str::new("alice@example.org"),
                Str::new(&folder),
                out,
                cap,
                len,
            )
        });
        assert_eq!(code, status::INVALID);
        assert!(text.contains("nothing is overwritten"), "{text}");
        let other = base.join("other").display().to_string();
        // SAFETY: as above.
        let (code, text) = answered(|out, cap, len| unsafe {
            xmip_operator_request_v1(Str::new("CN=alice"), Str::new(&other), out, cap, len)
        });
        assert_eq!(code, status::INVALID);
        assert!(text.contains("person"), "{text}");

        let chain = base
            .join("phone")
            .join("operator.pem")
            .display()
            .to_string();
        // SAFETY: as above.
        let (code, said) = answered(|out, cap, len| unsafe {
            xmip_operator_keep_v1(Str::new(&chain), Str::new("first"), 0, out, cap, len)
        });
        assert_eq!(code, status::OK, "{said}");
        // SAFETY: as above.
        let (code, said) = answered(|out, cap, len| unsafe {
            xmip_operator_keep_v1(Str::new(&chain), Str::new("over"), 0, out, cap, len)
        });
        assert_eq!(code, status::INVALID);
        assert!(said.contains("nothing is overwritten"), "{said}");
        assert_eq!(
            std::fs::read_to_string(&chain).expect("the chain should be kept"),
            "first"
        );
        // SAFETY: as above.
        let (code, said) = answered(|out, cap, len| unsafe {
            xmip_operator_keep_v1(Str::new(&chain), Str::new("second"), 1, out, cap, len)
        });
        assert_eq!(code, status::OK, "{said}");
        assert_eq!(
            std::fs::read_to_string(&chain).expect("the chain should be kept"),
            "second"
        );
    }

    #[test]
    fn a_keeper_signs_the_information_and_the_two_halves_make_a_request() {
        let keeper = provision::KeyPair::generate().expect("a key pair should be made");
        let point = keeper.point().to_vec();
        // SAFETY: every pointer is to live, writable storage of its size.
        let (code, information) = bytes(|out, cap, len| unsafe {
            xmip_operator_information_v1(
                Str::new("alice@example.org"),
                Slice::new(&point),
                out,
                cap,
                len,
            )
        });
        assert_eq!(code, status::OK);
        let signature = keeper
            .sign(&information)
            .expect("the keeper should sign the information");
        // SAFETY: as above.
        let (code, text) = answered(|out, cap, len| unsafe {
            xmip_operator_assemble_v1(
                Slice::new(&information),
                Slice::new(&signature),
                out,
                cap,
                len,
            )
        });
        assert_eq!(code, status::OK, "{text}");
        assert!(text.contains("CERTIFICATE REQUEST"), "{text}");

        // SAFETY: as above.
        let (code, text) = answered(|out, cap, len| unsafe {
            xmip_operator_assemble_v1(
                Slice::new(&information),
                Slice::new(b"no signature"),
                out,
                cap,
                len,
            )
        });
        assert_eq!(code, status::INVALID);
        assert!(text.contains("keeper"), "{text}");
        // SAFETY: as above.
        let (code, said) = bytes(|out, cap, len| unsafe {
            xmip_operator_information_v1(
                Str::new("alice@example.org"),
                Slice::new(b"no"),
                out,
                cap,
                len,
            )
        });
        assert_eq!(code, status::INVALID, "{}", String::from_utf8_lossy(&said));
    }

    #[cfg(feature = "node")]
    #[test]
    fn a_sign_against_a_configuration_without_an_authority_is_refused_in_words() {
        // SAFETY: as above.
        let (code, text) = answered(|out, cap, len| unsafe {
            xmip_operator_sign_v1(Str::new("no-such-node.xmip"), Str::empty(), out, cap, len)
        });
        assert_eq!(code, status::INVALID);
        // Its trust reads it first, and with no authority beside it trusts
        // nothing (ADR-0031, amendment 2026-11-19).
        assert!(
            text.contains("no cluster authority's certificate"),
            "{text}"
        );
    }
}
