//! Section 8's typed, optional traffic measurements in link-array order.
#![expect(
    unsafe_code,
    reason = "the caller lends a live handle and a writable output array"
)]

use super::{Read, fill_list};
use crate::ffi::rule::fill;
use abi::ffi::status;
use abi::operate::publication::{LinkTraffic, Publication};

/// The link array's measured traffic, including explicit availability flags.
///
/// # Safety
/// `publication` is null or live; `out` has `cap` writable entries; `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_publication_link_traffic_v1(
    publication: *const Publication,
    out: *mut LinkTraffic,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    let filled = |read: &Read| {
        let entries = read.links().iter().map(|link| LinkTraffic {
            journeys: u8::from(link.traffic.journeys),
            has_bytes: u8::from(link.traffic.payload_bytes.is_some()),
            has_rate: u8::from(link.traffic.payload_rate.is_some()),
            has_journey_rate: u8::from(link.traffic.journeys && link.traffic.rate_known),
            streams: u8::from(link.traffic.streams),
            has_stream_rate: u8::from(link.traffic.streams && link.traffic.rate_known),
            payload_bytes: link.traffic.payload_bytes.unwrap_or(0),
            payload_rate: link.traffic.payload_rate.unwrap_or(0.0),
        });
        // SAFETY: the caller lends enough writable entries and a writable length.
        unsafe { fill(entries, out.cast(), cap, out_len) };
    };
    // SAFETY: the handle is null or live for this call.
    abi::guarded(status::PANIC, || unsafe { fill_list(publication, filled) })
}
