//! `xmip_operate.h` sections 17 and 24: an act asked of the node a remote
//! handle reaches — an action on objects of one type, or on its secrets — as the identity
//! the handle's connection proves, or as a caller this process holds, the
//! node vouching for it. The node admits each by role; this lays its
//! outcome out as the header's status and decides nothing (`super`).
#![expect(
    unsafe_code,
    reason = "each export reads a remote handle and the texts a surface handed over, and \
              writes the node's answer where it was told"
)]

use abi::ffi::{Str, status};
use abi::operate::remote::Remote as RemoteHandle;
use serde::Deserialize;

use super::Held;
use crate::ffi::rule::refuse;
use crate::ffi::text::{scope_text, texts, with_held};
use action::ActionId;
use runtime::plane::Outcome;
use serde_json::{Value, json};

/// One object an act is asked on: what it is called at the node, and the
/// state its asker found it in, either left out empty.
#[derive(Default, Deserialize)]
#[serde(default, deny_unknown_fields)]
struct Object {
    target: String,
    expected: String,
}

/// The action `action` (section 30) on each of `objects` — a JSON array of
/// `{"target","expected"}`, each what an object of the node at `node` is
/// called there and the state its asker found it in — in one call, as the
/// identity the certificate proves — or, for `caller` a handle this
/// process holds a caller by (section 18), as that caller, the node
/// vouching for it; 0 for this side itself. `XMIP_OK` with what came of
/// each in `out`, `{"results":[{"target","status","said"}]}` in the
/// objects' order, each status the outcome's: `XMIP_OK` taken;
/// `XMIP_E_AUTH` refused by role, or no one; `XMIP_E_NOT_FOUND` refused by
/// the node; `XMIP_E_INVALID` no action Xmip declares; `XMIP_E_IO` Xmip
/// Storage did not answer; `XMIP_E_AGAIN` asked — not a failure.
/// `XMIP_E_UNAVAILABLE` with why in `out` where the node did not answer;
/// `XMIP_E_MALFORMED` where `objects` does not read, with why in `out`
/// where it is UTF-8.
///
/// # Safety
/// `remote` is a live handle; the strings point at their stated lengths;
/// `out` has room for `cap` bytes and `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_remote_act_v1(
    remote: *const RemoteHandle,
    caller: u64,
    node: Str,
    action: u32,
    objects: Str,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    let acted = |held: &Held| {
        // SAFETY: the caller's contract is this export's, passed on whole.
        unsafe { remote_act(held, caller, (node, action, objects), out, cap, out_len) }
    };
    // SAFETY: `remote` is a live handle per the contract above.
    abi::guarded(status::PANIC, || unsafe {
        with_held(remote, status::INVALID, acted)
    })
}

/// [`xmip_remote_act_v1`] over the remote held, within its guard.
///
/// # Safety
/// As [`xmip_remote_act_v1`].
unsafe fn remote_act(
    held: &Held,
    caller: u64,
    (node, action, objects): (Str, u32, Str),
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    let strings = [node, objects];
    // SAFETY: per the contract above.
    let Some([node, objects]) = (unsafe { texts(&strings) }) else {
        return status::MALFORMED;
    };
    let asked: Vec<Object> = match serde_json::from_str(objects) {
        Ok(asked) => asked,
        Err(unread) => {
            // SAFETY: per the contract above.
            unsafe { refuse(&unread.to_string(), out, cap, out_len) };
            return status::MALFORMED;
        }
    };
    let pairs: Vec<(&str, &str)> = asked
        .iter()
        .map(|one| (one.target.as_str(), one.expected.as_str()))
        .collect();
    let (code, answer) = match held
        .remote
        .act(caller, node, ActionId::from_wire(action), &pairs)
    {
        Ok(answers) => {
            let results: Vec<Value> = asked
                .iter()
                .zip(answers)
                .map(|(one, (outcome, said))| {
                    json!({ "target": one.target, "status": status_of(outcome), "said": said })
                })
                .collect();
            (status::OK, json!({ "results": results }).to_string())
        }
        Err(why) => (status::UNAVAILABLE, why),
    };
    // SAFETY: per the contract above.
    unsafe { refuse(&answer, out, cap, out_len) };
    code
}

/// The status an outcome of the node's crosses as.
const fn status_of(outcome: Outcome) -> i32 {
    match outcome {
        Outcome::Taken => status::OK,
        Outcome::Denied => status::AUTH,
        Outcome::Refused => status::NOT_FOUND,
        Outcome::Invalid => status::INVALID,
        Outcome::Failed => status::IO,
        Outcome::Asked => status::AGAIN,
    }
}

/// Set the secret `name` of `kind` to `value` through the node at `node`
/// (section 24; ADR-0019, amendment 2026-10-29), as the identity the
/// handle's connection proves — or, for `caller` a handle this process
/// holds a caller by (section 18), as that caller, the node vouching for
/// it; 0 for this side itself; the node admits it by role and audits it
/// with the name, never the value. The sentence in `said`.
///
/// # Safety
/// `remote` is a live handle; the strings point at their stated lengths;
/// `said` has room for `cap` bytes and `said_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_secret_v1(
    remote: *const RemoteHandle,
    caller: u64,
    node: Str,
    name: Str,
    kind: Str,
    value: Str,
    said: *mut u8,
    cap: usize,
    said_len: *mut usize,
) -> i32 {
    let set = |held: &Held| {
        let strings = [node, name, kind, value];
        // SAFETY: the strings point at their stated lengths per the
        // contract above.
        let Some([node, name, kind, value]) = (unsafe { texts(&strings) }) else {
            return status::MALFORMED;
        };
        let (code, sentence) = match held.remote.set_secret(caller, node, (name, kind, value)) {
            Ok((outcome, sentence)) => (status_of(outcome), sentence),
            Err(why) => (status::UNAVAILABLE, why),
        };
        // SAFETY: `said` has room for `cap` bytes and `said_len` is
        // writable per the contract above.
        unsafe { refuse(&sentence, said, cap, said_len) };
        code
    };
    // SAFETY: `remote` is a live handle per the contract above.
    abi::guarded(status::PANIC, || unsafe {
        with_held(remote, status::INVALID, set)
    })
}

/// The secrets the node at `node` keeps, JSON, never a value (section 24),
/// asked as `xmip_secret_v1` asks, `caller` alike:
/// written into `out`, its true length in `out_len` whether or not it fit.
///
/// # Safety
/// `remote` is a live handle; `node` points at its stated length; `out`
/// has room for `cap` bytes and `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_secrets_v1(
    remote: *const RemoteHandle,
    caller: u64,
    node: Str,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    let listed = |held: &Held| {
        // SAFETY: `node` points at its stated length per the contract above.
        let Some(node) = (unsafe { scope_text(&node) }) else {
            return status::MALFORMED;
        };
        let (code, text) = match held.remote.secrets(caller, node) {
            Ok(listed) => {
                let text = listed.to_string();
                let code = if text.len() > cap {
                    status::TRUNCATED
                } else {
                    status::OK
                };
                (code, text)
            }
            // Refused by role, `REFUSED.`, or by the node, `REFUSED:`.
            Err(why) if why.starts_with("REFUSED.") => (status::AUTH, why),
            Err(why) if why.starts_with("REFUSED") => (status::NOT_FOUND, why),
            Err(why) if why.starts_with("FAILED") => (status::IO, why),
            Err(why) => (status::UNAVAILABLE, why),
        };
        // SAFETY: `out` has room for `cap` bytes and `out_len` is writable
        // per the contract above.
        unsafe { refuse(&text, out, cap, out_len) };
        code
    };
    // SAFETY: `remote` is a live handle per the contract above.
    abi::guarded(status::PANIC, || unsafe {
        with_held(remote, status::INVALID, listed)
    })
}
