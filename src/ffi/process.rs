//! `xmip_operate.h` section 13: a System Process, declared (ADR-0053
//! clause 3). The exports only — the words and the text are `node`'s
//! ([`node::Declaration`], [`node::Standing`]), the file, its directory and
//! its reading the runtime's ([`runtime::declared`]); a .NET program declares
//! itself and takes its declaration away here, the estate's tooling lists
//! the declarations and takes away those whose process is gone, and neither
//! writes, reads nor removes a file of its own.
//!
//! In `ffi/`, the one folder of this crate that may hold unsafe code
//! (ADR-0050, amendment 2026-11-16): it reads what a surface handed over and
//! writes its answer where it was told.
#![expect(
    unsafe_code,
    reason = "each export reads what a surface handed over and writes its answer where it was \
              told"
)]

use std::path::{Path, PathBuf};

use abi::ffi::{Str, status};
use serde_json::{Map, Value, json};

use crate::Refusal;
use crate::ffi::audit::pairs;
use crate::ffi::rule::refuse;
use crate::ffi::text::{object, scope_text, tell, texts};
use runtime::declared;

/// `xmip_process_declare_v1`: [`declared::declare`], the file left
/// standing for the caller to take away where its process ends.
///
/// # Safety
/// As the header states: every `Str` readable for its length, `properties`
/// holding `properties_len` of them, `out` room for `cap` bytes, `out_len`
/// writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_process_declare_v1(
    name: Str<'_>,
    location: Str<'_>,
    purpose: Str<'_>,
    properties: *const Str<'_>,
    properties_len: usize,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        if !properties_len.is_multiple_of(2) || (properties.is_null() && properties_len > 0) {
            return status::INVALID;
        }

        let strings = [name, location, purpose];
        // SAFETY: the caller upholds the header's contract on every string.
        let Some([name, location, purpose]) = (unsafe { texts(strings) }) else {
            return status::MALFORMED;
        };
        // SAFETY: `properties` holds `properties_len` strings per the contract.
        let Some(said) = (unsafe { pairs::<Vec<(String, String)>>(properties, properties_len) })
        else {
            return status::MALFORMED;
        };

        let said = node::Purpose::declared(purpose).and_then(|purpose| {
            said.iter().try_fold(
                node::Declaration::new(name, location, purpose)?,
                |declaration, (key, value)| declaration.with(key, value.as_str()),
            )
        });

        let declared = said.map_err(Refusal::Invalid).and_then(|declaration| {
            let standing = declared::declare(&declaration)?;
            Ok(standing.handed_over().display().to_string())
        });

        // SAFETY: `out` has room for `cap` bytes and `out_len` is writable.
        unsafe { tell(declared, out, cap, out_len) }
    })
}

/// `xmip_process_declarations_v1`: [`declared::standing`], as the header's
/// JSON.
///
/// # Safety
/// As the header states: `directory` readable for its length, `out` room
/// for `cap` bytes, `out_len` writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_process_declarations_v1(
    directory: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        // SAFETY: the caller upholds the header's contract on `directory`.
        let Some(directory) = (unsafe { scope_text(directory) }) else {
            return status::MALFORMED;
        };
        let explicit = !directory.is_empty();
        let directory = if directory.is_empty() {
            declared::directory()
        } else {
            PathBuf::from(directory)
        };

        // SAFETY: `out` has room for `cap` bytes and `out_len` is writable.
        unsafe { refuse(&standing(&directory, explicit), out, cap, out_len) };
        status::OK
    })
}

/// Every declaration standing in `directory`, as the header's JSON.
fn standing(directory: &Path, explicit: bool) -> String {
    let processes = declared::discover(explicit.then_some(directory))
        .into_iter()
        .map(|standing| {
            let said: Map<String, Value> = standing
                .declaration
                .said
                .into_iter()
                .map(|(key, value)| (key, Value::String(value)))
                .collect();

            object([
                ("file", Value::String(standing.file.display().to_string())),
                ("name", json!(standing.declaration.name)),
                ("location", json!(standing.declaration.location)),
                ("purpose", json!(standing.declaration.purpose.word())),
                ("pid", json!(standing.pid)),
                ("started_unix", json!(standing.started_unix)),
                ("path", json!(standing.path)),
                ("said", Value::Object(said)),
            ])
        })
        .collect();
    object([
        ("directory", Value::String(directory.display().to_string())),
        ("processes", processes),
    ])
    .to_string()
}

/// `xmip_process_undeclare_v1`: [`declared::undeclare`], the declaration
/// standing in `file` taken away — by its holder where its process ends, or
/// by a reader whose listing found its process gone.
///
/// # Safety
/// As the header states: `file` readable for its length, `out` room for
/// `cap` bytes, `out_len` writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_process_undeclare_v1(
    file: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        // SAFETY: the caller upholds the header's contract on `file`.
        let Some(file) = (unsafe { scope_text(file) }) else {
            return status::MALFORMED;
        };

        let undeclared = declared::undeclare(Path::new(file))
            .map(|()| String::new())
            .map_err(|failed| {
                // Not a declaration's file: a wrong call, the file kept.
                if failed.kind() == std::io::ErrorKind::InvalidInput {
                    Refusal::Invalid(failed.to_string())
                } else {
                    Refusal::from(failed)
                }
            });

        // SAFETY: `out` has room for `cap` bytes and `out_len` is writable.
        unsafe { tell(undeclared, out, cap, out_len) }
    })
}

#[cfg(test)]
mod tests {
    use std::assert_matches;

    use super::*;

    #[test]
    fn the_exports_have_the_shapes_the_binding_declares() {
        let _: abi::operate::process::DeclareFn = xmip_process_declare_v1;
        let _: abi::operate::process::DeclarationsFn = xmip_process_declarations_v1;
        let _: abi::operate::process::UndeclareFn = xmip_process_undeclare_v1;
    }

    fn answer(code: i32, buffer: &[u8], length: usize) -> (i32, String) {
        (
            code,
            String::from_utf8_lossy(&buffer[..length]).into_owned(),
        )
    }

    #[test]
    fn a_process_declares_itself_and_is_listed_with_what_it_said() {
        let directory = file::temporary::Folder::new("operate-process-declared");
        let pairs = [Str::new("stress"), Str::new("normal")];
        let mut buffer = vec![0u8; 4096];
        let mut length = 0usize;
        let scope = configure::fixture::test_cluster().scope();

        // SAFETY: every string is alive for the call; the buffer has room.
        let (code, file) = answer(
            unsafe {
                xmip_process_declare_v1(
                    Str::new("xmip-ffi-test"),
                    Str::new(&scope),
                    Str::new("test"),
                    pairs.as_ptr(),
                    pairs.len(),
                    buffer.as_mut_ptr(),
                    buffer.len(),
                    &raw mut length,
                )
            },
            &buffer,
            length,
        );
        assert_eq!(code, status::OK, "{file}");
        let file = PathBuf::from(file);
        let within = directory.join(
            file.file_name()
                .expect("a declaration should be handed over as a file"),
        );
        std::fs::rename(&file, &within).expect("the declaration should move where this test reads");

        let place = directory.display().to_string();
        // SAFETY: as above.
        let (code, listed) = answer(
            unsafe {
                xmip_process_declarations_v1(
                    Str::new(&place),
                    buffer.as_mut_ptr(),
                    buffer.len(),
                    &raw mut length,
                )
            },
            &buffer,
            length,
        );
        assert_eq!(code, status::OK);
        let listed: Value = serde_json::from_str(&listed).expect("the declarations should be JSON");
        let process = &listed["processes"][0];
        assert_eq!(process["name"], "xmip-ffi-test");
        assert_eq!(process["purpose"], "test");
        assert_eq!(process["said"]["stress"], "normal");
        assert_eq!(process["pid"], std::process::id());

        let held = within.display().to_string();
        // SAFETY: as above.
        let (code, said) = answer(
            unsafe {
                xmip_process_undeclare_v1(
                    Str::new(&held),
                    buffer.as_mut_ptr(),
                    buffer.len(),
                    &raw mut length,
                )
            },
            &buffer,
            length,
        );
        assert_eq!(code, status::OK, "{said}");
        assert_matches!(
            std::fs::exists(&within),
            Ok(false),
            "taken away by its holder"
        );
    }

    #[test]
    fn a_file_that_is_no_declarations_is_refused_in_a_sentence_and_kept() {
        let directory = file::temporary::Folder::new("operate-process-refused");
        let kept = directory.join("other-7.toml");
        std::fs::write(&kept, "kept").expect("the other file should be written");
        let named = kept.display().to_string();
        let mut buffer = vec![0u8; 512];
        let mut length = 0usize;

        // SAFETY: the string is alive for the call; the buffer has room.
        let (code, said) = answer(
            unsafe {
                xmip_process_undeclare_v1(
                    Str::new(&named),
                    buffer.as_mut_ptr(),
                    buffer.len(),
                    &raw mut length,
                )
            },
            &buffer,
            length,
        );

        assert_eq!(code, status::INVALID);
        assert!(said.starts_with("REFUSED"), "{said}");
        assert_matches!(
            std::fs::exists(&kept),
            Ok(true),
            "not a declaration's, so not removed"
        );
    }

    #[test]
    fn a_purpose_that_is_no_word_is_refused_in_a_sentence() {
        let mut buffer = vec![0u8; 512];
        let mut length = 0usize;

        // SAFETY: every string is alive for the call; the buffer has room.
        let (code, said) = answer(
            unsafe {
                xmip_process_declare_v1(
                    Str::new("xmip-ffi-test"),
                    Str::empty(),
                    Str::new("production"),
                    std::ptr::null(),
                    0,
                    buffer.as_mut_ptr(),
                    buffer.len(),
                    &raw mut length,
                )
            },
            &buffer,
            length,
        );

        assert_eq!(code, status::INVALID);
        assert!(said.starts_with("REFUSED"), "{said}");
    }
}
