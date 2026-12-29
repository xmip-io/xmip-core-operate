//! `xmip_operate.h` section 26: a module library, probed (ADR-0012,
//! amendment 2026-11-17), and every module a path provides, those a program
//! carried among them (`runtime::provided`). The exports only: the opening and the judgment are
//! the runtime loader's (`runtime::ffi::probed`), the one a node opens its
//! modules with, and every surface shows what this answers.
//!
//! In `ffi/`, the one folder of this crate that may hold unsafe code
//! (ADR-0050, amendment 2026-11-16): it reads the path a surface handed over
//! and writes its answer where it was told.
#![expect(
    unsafe_code,
    reason = "the export reads the path a surface handed over and writes its answer where it was \
              told"
)]

use abi::ffi::{CreateModuleFn, Str, status};

use crate::Refusal;
use crate::ffi::rule::refuse;
use crate::ffi::text::{answer, scope_text, tell};
use crate::module_probe;

/// `xmip_module_probe_v1`: `crate::module_probe::probe`, the one the command
/// line calls, answered as the header's JSON.
///
/// # Safety
/// As the header states: `library` readable for its length, `out` room for
/// `cap` bytes, `out_len` writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_module_probe_v1(
    library: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        // SAFETY: the caller upholds the header's contract on `library`:
        // its bytes are the caller's, alive for the call, and not freed.
        let Some(library) = (unsafe { scope_text(library) }) else {
            return status::MALFORMED;
        };

        let answer = module_probe::probe(library).to_json().to_string();

        // SAFETY: `out` has room for `cap` bytes and `out_len` is writable,
        // per the contract; the answer takes the text shape a refusal does.
        unsafe { refuse(&answer, out, cap, out_len) };
        status::OK
    })
}

/// `xmip_modules_v1`: `crate::module_probe::provided`, every module the
/// program carried and those in the folder `path`, answered as the header's
/// JSON.
///
/// # Safety
/// As [`xmip_module_probe_v1`].
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_modules_v1(
    path: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller upholds the header's contract, passed on whole.
    unsafe {
        answer(path, Str::empty(), out, cap, out_len, |path, _| {
            module_probe::provided(path).map_err(Refusal::Invalid)
        })
    }
}

/// `xmip_module_carry_v1`: `runtime::provided::carry`, the module a program
/// links found from then on as one on a path is.
///
/// # Safety
/// As the header states: `create` null or an entrypoint that lives as long
/// as the process, `out` room for `cap` bytes, `out_len` writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_module_carry_v1(
    create: Option<CreateModuleFn>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        let said = create
            .ok_or_else(|| "no entrypoint: a module is carried by its own".to_string())
            .and_then(runtime::provided::carry)
            .map(|()| String::new())
            .map_err(Refusal::Invalid);

        // SAFETY: `out` has room for `cap` bytes and `out_len` is writable,
        // per the contract.
        unsafe { tell(said, out, cap, out_len) }
    })
}

#[cfg(test)]
mod tests {
    use super::*;
    use serde_json::json;

    #[test]
    fn the_export_has_the_shape_the_binding_declares() {
        let _: abi::operate::module_probe::ModuleProbeFn = xmip_module_probe_v1;
        let _: abi::operate::module_probe::ModuleProbeFn = xmip_modules_v1;
        let _: abi::operate::module_probe::ModuleCarryFn = xmip_module_carry_v1;
    }

    fn asked(library: &str) -> serde_json::Value {
        let mut out = vec![0_u8; 4096];
        let mut len = 0_usize;

        // SAFETY: a borrowed string, a buffer of its stated room and a
        // writable length, as the header requires.
        let code = unsafe {
            xmip_module_probe_v1(Str::new(library), out.as_mut_ptr(), out.len(), &raw mut len)
        };

        assert_eq!(code, status::OK);
        assert!(len <= out.len(), "the answer fits");
        serde_json::from_slice(&out[..len]).expect("the answer should be JSON")
    }

    #[test]
    fn a_library_that_is_not_there_is_answered_unloadable_with_every_member() {
        let answer = asked("no_such_module_library.dll");

        assert_eq!(answer["library"], "no_such_module_library.dll");
        assert_eq!(answer["status"], status::NOT_FOUND);
        assert_eq!(answer["conforms"], false);
        assert_eq!(answer["provider"], "");
        assert_eq!(answer["abi_version"], 0);
        assert!(
            answer["unloadable"]
                .as_str()
                .is_some_and(|why| why.contains("would not open")),
            "{answer}"
        );
        assert_eq!(answer["log"], json!([]));
    }

    #[test]
    fn a_path_that_is_not_utf8_is_malformed() {
        let library = crate::ffi::text::unchecked(&[0xff, 0xfe]);
        let mut len = 0_usize;

        // SAFETY: two readable bytes; no room, and a writable length.
        let code = unsafe { xmip_module_probe_v1(library, std::ptr::null_mut(), 0, &raw mut len) };

        assert_eq!(code, status::MALFORMED);
    }
}
