//! What a surface says, written into the caller's buffer, its true length
//! in `out_len` whether or not it fit: the sentences about a scope, an
//! act's outcome said, an age, a figure, the six of them and the pressure
//! on what a node bounds, a value and a time to the second, who acts, and a
//! validation's verdict.
#![expect(
    unsafe_code,
    reason = "each export reads what a surface handed over and writes its sentence where it was \
              told"
)]

use abi::ffi::{Str, status};
use abi::operate::words::{outcome, sentence, text};

use crate::Refusal;
use crate::ffi::rule::refuse;
use crate::ffi::text::{answer, items, scope_text};
use crate::surface::acted::{self, ActOutcome};
use crate::surface::configuration_verdict::ConfigurationVerdict;
use crate::surface::english;
use crate::surface::figures::Figures;
use crate::surface::pressure_figures::PressureFigures;

/// The `len` strings at `strings`, owned, or `None` where one is not UTF-8.
///
/// # Safety
/// `strings` is null with `len` zero, or points at `len` readable strings.
unsafe fn texts(strings: *const Str<'_>, len: usize) -> Option<Vec<String>> {
    // SAFETY: per the contract above.
    let strings = unsafe { items(&strings, len) };
    strings
        .iter()
        // SAFETY: each string points at its stated length of readable bytes.
        .map(|text| unsafe { scope_text(*text) }.map(str::to_string))
        .collect()
}

/// Write `said` and answer `XMIP_OK`.
///
/// # Safety
/// `out` has room for `cap` bytes; `out_len` is writable.
unsafe fn written(said: &str, out: *mut u8, cap: usize, out_len: *mut usize) -> i32 {
    // SAFETY: per the contract above.
    unsafe { refuse(said, out, cap, out_len) };
    status::OK
}

/// `xmip_sentence_v1`: the sentence `which` (`XMIP_SENTENCE_*`) says of
/// `scope` on the surface `source`.
///
/// # Safety
/// `scope` and `source` point at their stated lengths of readable bytes;
/// `out` has room for `cap` bytes; `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_sentence_v1(
    which: i32,
    scope: Str<'_>,
    source: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is `answer`'s, passed on whole.
    unsafe {
        answer(
            scope,
            source,
            out,
            cap,
            out_len,
            |scope, source| match which {
                sentence::NOTHING_AT => Ok(english::nothing_at(scope, source)),
                sentence::NOTHING_BENEATH => Ok(english::nothing_beneath(scope, source)),
                sentence::NOTHING_MEASURED => Ok(english::nothing_measured(scope, source)),
                _ => Err(Refusal::Invalid(format!(
                    "{which} is no sentence of section 28.3"
                ))),
            },
        )
    }
}

/// `xmip_act_said_v1`: an act's outcome (`XMIP_ACTED_*`) and the node's
/// words as a person reads them: `OK.`, `ASKED.`, `REFUSED:` or
/// `UNCERTAIN:`, then them.
///
/// # Safety
/// `result` points at its stated length of readable bytes; `out` has room
/// for `cap` bytes; `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_act_said_v1(
    which: i32,
    result: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        let came = match which {
            outcome::TAKEN => ActOutcome::Taken,
            outcome::ASKED => ActOutcome::Asked,
            outcome::REFUSED => ActOutcome::Refused,
            outcome::UNCERTAIN => ActOutcome::Uncertain,
            _ => return status::INVALID,
        };
        // SAFETY: the caller's contract is `answer`'s, passed on whole.
        unsafe {
            answer(result, Str::empty(), out, cap, out_len, |result, _| {
                Ok(came.said(result))
            })
        }
    })
}

/// `xmip_age_v1`: how long before `now` `observed` was, both Unix
/// nanoseconds: `12s ago`, `3m ago`, `2h ago`.
///
/// # Safety
/// `out` has room for `cap` bytes; `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_age_v1(
    observed: i64,
    now: i64,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        // SAFETY: per the contract above.
        unsafe { written(&english::age(observed, now), out, cap, out_len) }
    })
}

/// `xmip_figure_v1`: `value` with its thousands grouped, or a dash where
/// `has` says none was published.
///
/// # Safety
/// `out` has room for `cap` bytes; `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_figure_v1(
    has: u8,
    value: u64,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        let figure = english::figure((has != 0).then_some(value));
        // SAFETY: per the contract above.
        unsafe { written(&figure, out, cap, out_len) }
    })
}

/// `xmip_figures_line_v1`: the six figures — Streams, Messages, Journeys,
/// bytes, Retrying, Failed — in one line, each a dash where `has` says none
/// was published.
///
/// # Safety
/// `has` and `values` each point at six readable entries; `out` has room
/// for `cap` bytes; `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_figures_line_v1(
    has: *const u8,
    values: *const u64,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        let mut figures = Figures::none("");
        // SAFETY: six readable entries each, per the contract.
        if !unsafe { given(has, values, &mut figures.values) } {
            return status::INVALID;
        }
        // SAFETY: per the contract above.
        unsafe { written(&english::figures(&figures), out, cap, out_len) }
    })
}

/// `xmip_pressure_line_v1`: the pressure on what a node bounds —
/// `observe::Counted::PRESSURE`, in its order — in one line, each figure
/// `has` says was published as its word and its figure.
///
/// # Safety
/// `has` and `values` each point at ten readable entries; `out` has room
/// for `cap` bytes; `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_pressure_line_v1(
    has: *const u8,
    values: *const u64,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        let mut pressure = PressureFigures::none("");
        // SAFETY: ten readable entries each, per the contract.
        if !unsafe { given(has, values, &mut pressure.values) } {
            return status::INVALID;
        }
        // SAFETY: per the contract above.
        unsafe { written(&english::pressure(&pressure), out, cap, out_len) }
    })
}

/// `figures` as `has` and `values` give them, one entry each; `false`
/// where either is null.
///
/// # Safety
/// `has` and `values` are null or each point at `figures.len()` readable
/// entries.
unsafe fn given(has: *const u8, values: *const u64, figures: &mut [Option<u64>]) -> bool {
    if has.is_null() || values.is_null() {
        return false;
    }
    // SAFETY: `has` points at `figures.len()` readable entries, per the
    // contract.
    let published = unsafe { items(&has, figures.len()) };
    // SAFETY: as `has`, for `values`.
    let values = unsafe { items(&values, figures.len()) };
    for ((figure, has), value) in figures.iter_mut().zip(published).zip(values) {
        *figure = (*has != 0).then_some(*value);
    }
    true
}

/// `xmip_text_v1`: `value` as a surface shows it (`XMIP_TEXT_*`): itself or
/// a dash where it is blank; or an RFC 3339 time without its fraction.
///
/// # Safety
/// `value` points at its stated length of readable bytes; `out` has room
/// for `cap` bytes; `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_text_v1(
    which: i32,
    value: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is `answer`'s, passed on whole.
    unsafe {
        answer(
            value,
            Str::empty(),
            out,
            cap,
            out_len,
            |value, _| match which {
                text::VALUE => Ok(english::value(value).to_string()),
                text::TO_THE_SECOND => Ok(english::to_the_second(value)),
                text::RATE => {
                    crate::surface::throughput::named_rate(value).map_err(Refusal::Invalid)
                }
                text::BYTE_SIZE | text::BYTE_RATE => value
                    .parse::<f64>()
                    .map(|number| match which {
                        text::BYTE_SIZE => crate::surface::throughput::byte_size(number),
                        text::BYTE_RATE => crate::surface::throughput::byte_rate(number),
                        _ => crate::surface::throughput::rate(number),
                    })
                    .map_err(|why| {
                        Refusal::Invalid(format!("A measurement must be numeric: {why}"))
                    }),
                _ => Err(Refusal::Invalid(format!(
                    "{which} is no text of section 28.3"
                ))),
            },
        )
    }
}

/// `xmip_who_v1`: who acts — `stated`, trimmed, where it names someone,
/// else `user`, the account the surface runs as.
///
/// # Safety
/// As section 10's shape: both texts readable for their lengths; `out` has
/// room for `cap` bytes; `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_who_v1(
    stated: Str<'_>,
    user: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is `answer`'s, passed on whole.
    unsafe {
        answer(stated, user, out, cap, out_len, |stated, user| {
            Ok(acted::who(Some(stated), user))
        })
    }
}

/// `xmip_validated_v1`: the sentence the runtime's verdict on `path` says,
/// its status and the problems it listed.
///
/// # Safety
/// `path` points at its stated length of readable bytes; `problems` holds
/// `problems_len` readable strings; `out` has room for `cap` bytes;
/// `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_validated_v1(
    path: Str<'_>,
    code: i32,
    problems: *const Str<'_>,
    problems_len: usize,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        if problems.is_null() && problems_len > 0 {
            return status::INVALID;
        }
        // SAFETY: the caller upholds the header's contract on `path`.
        let path = unsafe { scope_text(path) };
        // SAFETY: and on every string `problems` holds.
        let problems = unsafe { texts(problems, problems_len) };
        let (Some(path), Some(problems)) = (path, problems) else {
            return status::MALFORMED;
        };
        let verdict = ConfigurationVerdict::validated(path, code, problems);
        // SAFETY: per the contract above.
        unsafe { written(&verdict.said, out, cap, out_len) }
    })
}

#[cfg(test)]
mod tests {
    use super::*;
    use abi::operate::words::FiguresLineFn;

    // What `line` writes of `has` and `values`.
    fn said(line: FiguresLineFn, has: &[u8], values: &[u64]) -> String {
        let (mut out, mut len) = ([0u8; 256], 0usize);
        // SAFETY: entries as many as the export reads; a writable buffer.
        let code = unsafe {
            line(
                has.as_ptr(),
                values.as_ptr(),
                out.as_mut_ptr(),
                out.len(),
                &raw mut len,
            )
        };
        assert_eq!(code, status::OK);
        String::from_utf8(out[..len].to_vec()).expect("the line should be UTF-8")
    }

    #[test]
    fn every_export_has_the_shape_the_binding_declares() {
        use abi::operate::words;

        let _: words::SentenceFn = xmip_sentence_v1;
        let _: words::ActSaidFn = xmip_act_said_v1;
        let _: words::AgeFn = xmip_age_v1;
        let _: words::FigureFn = xmip_figure_v1;
        let _: FiguresLineFn = xmip_figures_line_v1;
        let _: FiguresLineFn = xmip_pressure_line_v1;
        let _: words::TextFn = xmip_text_v1;
        let _: words::SaidFn = xmip_who_v1;
        let _: words::ValidatedFn = xmip_validated_v1;
    }

    #[test]
    fn the_pressure_line_says_only_what_was_published_and_the_six_dash_the_rest() {
        let mut has = [0u8; 10];
        let mut values = [0u64; 10];
        (has[0], values[0]) = (1, 40);
        (has[7], values[7]) = (1, 120);
        assert_eq!(
            said(xmip_pressure_line_v1, &has, &values),
            "threads 40  waited_ms 120"
        );
        assert_eq!(said(xmip_pressure_line_v1, &[0; 10], &[0; 10]), "");
        assert_eq!(
            said(
                xmip_figures_line_v1,
                &[1, 0, 0, 0, 0, 0],
                &[3, 0, 0, 0, 0, 0]
            ),
            english::figures(&Figures {
                values: [Some(3), None, None, None, None, None],
                ..Figures::none("")
            })
        );

        let (mut out, mut len) = ([0u8; 8], 0usize);
        let (nothing, out_at) = (core::ptr::null(), out.as_mut_ptr());
        // SAFETY: null entries are refused before anything is read.
        let refused =
            unsafe { xmip_pressure_line_v1(nothing, values.as_ptr(), out_at, 8, &raw mut len) };
        assert_eq!(refused, status::INVALID);
    }
}
