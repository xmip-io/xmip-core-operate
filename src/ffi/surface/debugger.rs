//! `xmip_operate.h` section 33: the debugger read or waited on, a
//! breakpoint set and one paused Journey read, in section 28.2's one asking
//! shape.
#![expect(
    unsafe_code,
    reason = "the caller supplies a live handle and text and output buffers"
)]

use abi::ffi::Str;
use abi::operate::surface::Surface as Handle;
use runtime::plane::DebuggerAsk;
use serde_json::Value;

use super::Held;
use super::asked::asking;
use crate::Refusal;
use crate::ffi::text::json_of;
use crate::surface::OperatorSurface;
use crate::surface::choice::Chosen;

/// `ask`, as the JSON `input` says it, of what the surface held is.
fn of_debugger(held: &Held, caller: u64, ask: DebuggerAsk, input: &str) -> Result<String, Refusal> {
    let asked: Value = json_of(input, "")?;
    let answer = match &*held.surface {
        Chosen::Listener(node) => node.debugger_as(caller, ask, &asked),
        Chosen::Snapshot(snapshot) => snapshot.debugger(ask, &asked),
    };
    answer.map(|answer| answer.to_string())
}

/// What answers `ask` of `caller`, as [`asking`] asks it.
fn saying(
    caller: u64,
    ask: DebuggerAsk,
) -> impl FnOnce(&Held, &str, &str) -> Result<String, Refusal> {
    move |held, input, _| of_debugger(held, caller, ask, input)
}

/// The debugger of the cluster of the surface's node, as it stands or once
/// it is past the revision the input names.
///
/// # Safety
/// As `asking`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_surface_debugger_v1(
    surface: *const Handle,
    caller: u64,
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    let answering = saying(caller, DebuggerAsk::State);
    // SAFETY: the export's contract is the common asking contract.
    unsafe { asking(surface, (input, argument), (out, cap, out_len), answering) }
}

/// The breakpoint the input says, set: its identifier and its sentence.
///
/// # Safety
/// As `asking`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_surface_set_breakpoint_v1(
    surface: *const Handle,
    caller: u64,
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    let answering = saying(caller, DebuggerAsk::SetBreakpoint);
    // SAFETY: the export's contract is the common asking contract.
    unsafe { asking(surface, (input, argument), (out, cap, out_len), answering) }
}

/// The paused Journey the input names, with a page of its content.
///
/// # Safety
/// As `asking`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_surface_paused_journey_v1(
    surface: *const Handle,
    caller: u64,
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    let answering = saying(caller, DebuggerAsk::PausedJourney);
    // SAFETY: the export's contract is the common asking contract.
    unsafe { asking(surface, (input, argument), (out, cap, out_len), answering) }
}
