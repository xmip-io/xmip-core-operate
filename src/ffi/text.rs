//! Text as it crosses the boundary from a surface: its `xmip_str` read as
//! `&str` for as long as the view lends it, which is the call. A `&str` is
//! lent the other way as abi's own `Str::new`, whose lifetime the compiler
//! holds the answer to. Every export of `xmip_operate.h` reads text through
//! [`scope_text`], a node's and a remote surface's alike, several texts at
//! once through [`texts`], bytes through [`slice_bytes`], a list a surface
//! lent through [`items`], what a handle holds through [`with_held`]; and the exports
//! that take two texts and answer one (sections 10 and 27) answer through
//! [`answer`], every export answering a refusal's status with its words
//! through [`tell`], a shape a surface hands as JSON read through
//! [`json_of`], and a JSON answer holding lists built through [`object`].
//! What a program lends with a callback crosses back to it as a
//! [`Context`].
#![expect(
    unsafe_code,
    reason = "a surface's text is read from the pointer it lent, an answer written into its \
              buffer, and a program's context carried to the thread that calls it back"
)]

use core::ffi::c_void;

use abi::ffi::{Slice, Str, status};
use serde::Deserialize;
use serde_json::Value;

use crate::Refusal;
use crate::ffi::rule::refuse;

/// The text a surface passed, as `&str` borrowed for as long as `scope`
/// lends it, or `None` if it is not UTF-8 — which the header says to answer
/// with `XMIP_E_MALFORMED`.
///
/// # Safety
/// `scope` must point at `scope.len` readable bytes, alive for the borrow it
/// lends, as the header requires of a view for the call it crosses in.
pub(crate) unsafe fn scope_text(scope: Str<'_>) -> Option<&str> {
    // SAFETY: the caller upholds the header's contract on `scope`.
    str::from_utf8(unsafe { slice_bytes(scope.as_slice()) }).ok()
}

/// Each text of `strings`, as [`scope_text`] reads it, borrowed for as long
/// as they lend it; `None` where one is not UTF-8.
///
/// # Safety
/// Each string must point at its stated length of readable bytes, alive for
/// the borrow it lends, as the header requires.
pub(crate) unsafe fn texts<const N: usize>(strings: [Str<'_>; N]) -> Option<[&str; N]> {
    let mut read = [""; N];
    for (place, string) in read.iter_mut().zip(strings) {
        // SAFETY: the caller upholds the header's contract on every string.
        *place = unsafe { scope_text(string) }?;
    }
    Some(read)
}

/// The `len` items a surface lent at `at`, as a slice borrowed no longer
/// than the pointer `at` is; empty for a null pointer or a zero length.
///
/// # Safety
/// `at` is null, or points at `len` readable items, alive while `at` is.
pub(crate) unsafe fn items<T>(at: &*const T, len: usize) -> &[T] {
    if at.is_null() || len == 0 {
        return &[];
    }

    // SAFETY: per the contract above.
    unsafe { core::slice::from_raw_parts(*at, len) }
}

/// `read` of what a handle this library gave out holds, borrowed no longer
/// than the call; `absent` for a null handle. Every handle of the header is
/// read back through this one, so no borrow of what it holds outlives the
/// export that read it.
///
/// # Safety
/// `handle` is null, or a live handle made from a `Held`, not freed while
/// `read` runs.
pub(crate) unsafe fn with_held<Handle, Held, T>(
    handle: *const Handle,
    absent: T,
    read: impl FnOnce(&Held) -> T,
) -> T {
    // SAFETY: per the contract above.
    match unsafe { handle.cast::<Held>().as_ref() } {
        Some(held) => read(held),
        None => absent,
    }
}

/// The bytes a surface lent as the header's `xmip_slice`, borrowed for as
/// long as `bytes` lends them; empty for `{ NULL, 0 }`. The crate's one
/// reading of a view's pointer.
///
/// # Safety
/// `bytes` must point at `bytes.len` readable bytes, alive for the borrow
/// it lends, as the header requires.
pub(crate) unsafe fn slice_bytes(bytes: Slice<'_>) -> &[u8] {
    if bytes.ptr.is_null() || bytes.len == 0 {
        return &[];
    }

    // SAFETY: the caller upholds the header's contract on `bytes` for the
    // borrow it lends.
    unsafe { core::slice::from_raw_parts(bytes.ptr, bytes.len) }
}

/// Read both texts, answer, and write the answer or the refusal in the
/// header's text shape: its true length in `out_len` whether or not it fit.
/// Every export of sections 10 and 27 is this call alone, so it is their
/// outermost frame and holds their panic guard (specification section 6).
///
/// # Safety
/// `input` and `argument` point at their stated lengths of readable bytes;
/// `out` has room for `cap` bytes; `out_len` is writable.
pub(crate) unsafe fn answer(
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
    answering: impl FnOnce(&str, &str) -> Result<String, Refusal>,
) -> i32 {
    abi::guarded(status::PANIC, || {
        // SAFETY: the caller upholds the header's contract on both texts:
        // their bytes are the caller's, alive for the call, and not freed.
        let Some([input, argument]) = (unsafe { texts([input, argument]) }) else {
            return status::MALFORMED;
        };

        // SAFETY: `out` has room for `cap` bytes and `out_len` is writable,
        // per the contract.
        unsafe { tell(answering(input, argument), out, cap, out_len) }
    })
}

/// `bytes` lent as the header's string whatever they hold: how a test lends
/// text that is not UTF-8, which only a producer breaking the header's
/// promise would, to see it refused. `Str::new` takes a `&str`, so the view
/// is built from the empty one, its lifetime tied to `bytes` all the same.
#[cfg(test)]
pub(crate) fn unchecked(bytes: &[u8]) -> Str<'_> {
    let mut text = Str::empty();
    text.ptr = bytes.as_ptr();
    text.len = bytes.len();
    text
}

/// What an export lent as the header's string, owned: how a test reads an
/// answer; empty for null.
///
/// # Panics
/// Where the export lent text that is not UTF-8, a defect the test reports.
#[cfg(test)]
pub(crate) fn lent(value: Str<'_>) -> String {
    // SAFETY: an export lends `len` readable bytes, alive while its test
    // reads them.
    unsafe { scope_text(value) }
        .expect("an export should lend UTF-8")
        .to_string()
}

/// An answer, or a refusal, written in the header's text shape: the answer
/// with `XMIP_OK`, a refusal's words with its status (section 3), so a full
/// disk is told `XMIP_E_IO` and a wrong call `XMIP_E_INVALID`.
///
/// # Safety
/// `out` has room for `cap` bytes; `out_len` is writable.
pub(crate) unsafe fn tell(
    said: Result<String, Refusal>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    let (code, text) = match said {
        Ok(answer) => (status::OK, answer),
        Err(refusal) => (refusal.status(), refusal.to_string()),
    };

    // SAFETY: `out` has room for `cap` bytes and `out_len` is writable, per
    // the contract; the text shape a refusal takes is the answer's.
    unsafe { refuse(&text, out, cap, out_len) };
    code
}

/// An answer's JSON object of `fields`, each value moved in where `json!`
/// would copy it whole, in the order given wherever a map keeps one.
pub(crate) fn object<const N: usize>(fields: [(&str, Value); N]) -> Value {
    Value::Object(
        fields
            .into_iter()
            .map(|(key, value)| (key.to_owned(), value))
            .collect(),
    )
}

/// `text` read as the JSON of `T`, or [`Refusal::Malformed`]: `said`, then
/// what did not read, a member left out or not known named, so every
/// export reading a shape a surface hands refuses it in one way.
pub(crate) fn json_of<'a, T: Deserialize<'a>>(text: &'a str, said: &str) -> Result<T, Refusal> {
    serde_json::from_str(text).map_err(|unread| Refusal::Malformed(format!("{said}{unread}")))
}

/// What a program lent with a callback, handed back to that callback on
/// whichever thread calls it, and never read or written here.
#[derive(Debug)]
pub(crate) struct Context(*mut c_void);

// SAFETY: the header makes the context the program's, handed only to its own
// callback, which the program makes callable from the threads it names;
// nothing here reads or writes through it.
unsafe impl Send for Context {}
// SAFETY: as above.
unsafe impl Sync for Context {}

impl Context {
    /// `context`, as the program lent it.
    pub(crate) const fn new(context: *mut c_void) -> Self {
        Self(context)
    }

    /// The pointer, taken through the whole wrapper so a closure moves the
    /// wrapper and not the bare pointer.
    pub(crate) const fn get(&self) -> *mut c_void {
        self.0
    }
}
