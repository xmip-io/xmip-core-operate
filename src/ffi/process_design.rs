//! `xmip_operate.h` section 31: a Work Process design viewed, edited,
//! checked and compiled. The exports only: what each is asked with and
//! answers is `crate::process_design`'s.
//!
//! In `ffi/`, the one folder of this crate that may hold unsafe code
//! (ADR-0050, amendment 2026-11-16).
#![expect(
    unsafe_code,
    reason = "each export reads the text a surface handed over and writes its answer where it \
              was told"
)]

use abi::ffi::Str;

use crate::ffi::text::answer;
use crate::process_design;

/// `xmip_process_design_view_v1`: the design as a designer draws it.
///
/// # Safety
/// As the header states: both texts readable, `out` room for `cap` bytes,
/// `out_len` writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_process_design_view_v1(
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller upholds the header's contract, passed on whole.
    unsafe { answer(input, argument, out, cap, out_len, process_design::view) }
}

/// `xmip_process_design_edit_v1`: the design's text with one edit made.
///
/// # Safety
/// As [`xmip_process_design_view_v1`].
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_process_design_edit_v1(
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller upholds the header's contract, passed on whole.
    unsafe { answer(input, argument, out, cap, out_len, process_design::edit) }
}

/// `xmip_process_design_check_v1`: what keeps the design from compiling.
///
/// # Safety
/// As [`xmip_process_design_view_v1`].
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_process_design_check_v1(
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller upholds the header's contract, passed on whole.
    unsafe { answer(input, argument, out, cap, out_len, process_design::check) }
}

/// `xmip_process_design_compile_v1`: the unit the design compiles to.
///
/// # Safety
/// As [`xmip_process_design_view_v1`].
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_process_design_compile_v1(
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller upholds the header's contract, passed on whole.
    unsafe { answer(input, argument, out, cap, out_len, process_design::compile) }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::ffi::module_probe::{xmip_module_carry_v1, xmip_modules_v1};
    use abi::ffi::status;
    use abi::operate::design::DesignFn;
    use serde_json::{Value, json};

    const DESIGN: &str = "<definitions xmlns=\"http://www.omg.org/spec/BPMN/20100524/MODEL\" \
                          id=\"D\" targetNamespace=\"urn:example\"><process id=\"Orders\" \
                          isExecutable=\"true\"><startEvent id=\"S\"/><endEvent id=\"E\"/>\
                          <sequenceFlow id=\"F\" sourceRef=\"S\" targetRef=\"E\"/></process>\
                          </definitions>";

    /// Every export of the section, in the shape the binding declares.
    const EXPORTS: [DesignFn; 4] = [
        xmip_process_design_view_v1,
        xmip_process_design_edit_v1,
        xmip_process_design_check_v1,
        xmip_process_design_compile_v1,
    ];

    fn room(call: impl FnOnce(*mut u8, usize, *mut usize) -> i32) -> (i32, String) {
        let mut out = vec![0_u8; 64 * 1024];
        let mut len = 0_usize;
        let code = call(out.as_mut_ptr(), out.len(), &raw mut len);
        out.truncate(len);
        (code, String::from_utf8(out).expect("UTF-8"))
    }

    fn asked(export: DesignFn, design: &str, argument: &Value) -> (i32, String) {
        let argument = argument.to_string();
        // SAFETY: two borrowed texts, a buffer of its stated room and a
        // writable length, as the header requires.
        room(|out, cap, len| unsafe {
            export(Str::new(design), Str::new(&argument), out, cap, len)
        })
    }

    /// The format this test links, carried as a program carries one.
    fn carry() {
        let format = process::export::design_format::<process_bpmn::Bpmn>;
        // SAFETY: an entrypoint of the header's type, a buffer of its stated
        // room and a writable length.
        let said =
            room(|out, cap, len| unsafe { xmip_module_carry_v1(Some(format), out, cap, len) });
        assert_eq!(said, (status::OK, String::new()));
    }

    fn json(text: &str) -> Value {
        serde_json::from_str(text).expect("JSON")
    }

    #[test]
    fn a_design_is_viewed_edited_checked_and_compiled_through_the_boundary() {
        carry();
        let [view, edit, check, compile] = EXPORTS;
        // SAFETY: two borrowed texts, the argument empty, and as `asked`.
        let (code, drawn) =
            room(|out, cap, len| unsafe { view(Str::new(DESIGN), Str::empty(), out, cap, len) });
        assert_eq!(code, status::OK, "{drawn}");
        assert_eq!(json(&drawn)["process"], "Orders");

        let rename = json!({ "edit": { "edit": "rename", "id": "S", "name": "Order in" } });
        let (code, edited) = asked(edit, DESIGN, &rename);
        assert_eq!(code, status::OK, "{edited}");
        assert!(edited.contains("name=\"Order in\""), "{edited}");
        assert_eq!(
            asked(check, &edited, &json!({ "format": "BPMN" })),
            (status::OK, r#"{"problems":[]}"#.to_string())
        );

        let named = json!({ "design": "orders.bpmn", "module": "orders-flow",
                            "version": [1, 2, 3] });
        let (code, unit) = asked(compile, &edited, &named);
        assert_eq!(code, status::OK, "{unit}");
        let unit = json(&unit);
        assert_eq!(unit["crate"], "orders-flow");
        let files = unit["files"].as_array().expect("files");
        let paths: Vec<&Value> = files.iter().map(|file| &file["path"]).collect();
        assert_eq!(paths, ["Cargo.toml", "src/lib.rs", "module.toml"]);
        assert!(
            files[0]["text"]
                .as_str()
                .is_some_and(|t| t.contains("1.2.3"))
        );
    }

    #[test]
    fn a_design_that_does_not_compile_is_said_by_element() {
        carry();
        let [_, _, check, compile] = EXPORTS;
        let flow = "<sequenceFlow id=\"F\" sourceRef=\"S\" targetRef=\"E\"/>";
        let broken = DESIGN.replace(flow, "");
        let (code, said) = asked(check, &broken, &json!({}));
        assert_eq!(code, status::OK, "{said}");
        let said = json(&said);
        let problems = said["problems"].as_array().expect("problems");
        assert!(problems.iter().any(|one| one["at"] == "S"), "{problems:?}");

        let named = json!({ "design": "a.bpmn", "module": "m" });
        let (code, refused) = asked(compile, &broken, &named);
        assert_eq!(code, status::INVALID);
        assert!(refused.contains("S: leads nowhere"), "{refused}");
    }

    /// What a surface got wrong is told apart from what the developer did:
    /// the argument is malformed, the design and the format are invalid.
    #[test]
    fn an_argument_not_the_one_asked_for_is_malformed_with_why() {
        carry();
        let [view, edit, check, compile] = EXPORTS;
        for (export, argument, said) in [
            (view, json!({ "designs": 1 }), "designs"),
            (check, json!(["bpmn"]), "invalid"),
            (edit, json!({}), "missing field `edit`"),
            (edit, json!({ "edit": "rename" }), "invalid type"),
            (compile, json!({ "design": "a.bpmn" }), "module"),
            (
                compile,
                json!({ "design": "a", "module": "m", "version": [1, 2] }),
                "invalid length",
            ),
        ] {
            let (code, why) = asked(export, DESIGN, &argument);
            assert_eq!(code, status::MALFORMED, "{argument}: {why}");
            assert!(why.contains(said), "{argument}: {why}");
        }
        let (code, why) = asked(view, DESIGN, &json!({ "format": "none-such" }));
        assert_eq!(code, status::INVALID);
        assert!(why.ends_with("there is bpmn"), "{why}");

        let bytes = crate::ffi::text::unchecked(&[0xff, 0xfe]);
        let mut len = 0_usize;
        for export in EXPORTS {
            // SAFETY: two readable bytes; no room, and a writable length.
            let code =
                unsafe { export(bytes, Str::empty(), std::ptr::null_mut(), 0, &raw mut len) };
            assert_eq!(code, status::MALFORMED);
        }
    }

    #[test]
    fn what_the_program_carried_is_enumerated_and_a_null_entrypoint_is_refused() {
        carry();
        // SAFETY: an empty text, a buffer of its stated room and a writable
        // length.
        let (code, found) =
            room(|out, cap, len| unsafe { xmip_modules_v1(Str::empty(), out, cap, len) });
        assert_eq!(code, status::OK, "{found}");
        let found = json(&found);
        let carried = &found["modules"][0];
        assert_eq!(carried["library"], "");
        assert_eq!(carried["module"], "design-format");
        assert_eq!(carried["standard"], "bpmn");
        assert_eq!(carried["conforms"], true);

        // SAFETY: as above; the header lets the entrypoint be null.
        let (code, why) =
            room(|out, cap, len| unsafe { xmip_module_carry_v1(None, out, cap, len) });
        assert_eq!(code, status::INVALID);
        assert!(why.contains("no entrypoint"), "{why}");

        // SAFETY: a borrowed text, and as above.
        let (code, why) = room(|out, cap, len| unsafe {
            xmip_modules_v1(Str::new("no/such/folder"), out, cap, len)
        });
        assert_eq!(code, status::INVALID);
        assert!(why.starts_with("no/such/folder: "), "{why}");
    }
}
