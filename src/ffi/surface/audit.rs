//! The selected surface's cluster audit, in section 28.2's common asking shape.
#![expect(
    unsafe_code,
    reason = "the caller supplies a live handle and text and output buffers"
)]

use abi::ffi::Str;
use abi::operate::surface::Surface as Handle;

use super::asked::asking;
use crate::Refusal;
use crate::ffi::text::json_of;
use crate::surface::choice::Chosen;

/// Read a page using the selected connection and its existing Operator authorization.
/// The server confines the query to its declared cluster; no path is accepted.
///
/// # Safety
/// The handle is live, both texts point at their lengths, and the output has `cap` bytes.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_surface_audit_v1(
    surface: *const Handle,
    caller: u64,
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the export's contract is the common asking contract.
    unsafe {
        asking(
            surface,
            (input, argument),
            (out, cap, out_len),
            |held, input, _| {
                let query: Vec<(String, String)> = json_of(input, "audit query")?;
                match &*held.surface {
                    Chosen::Listener(node) => {
                        node.audit_as(caller, &query).map(|page| page.to_string())
                    }
                    Chosen::Snapshot(_) => Err(Refusal::Unavailable(
                        "No audit connection is available for this loaded snapshot.".to_string(),
                    )),
                }
            },
        )
    }
}
