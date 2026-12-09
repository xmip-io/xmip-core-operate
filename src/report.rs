//! Section 25 as every surface asks it: the runtime's act on its list of
//! Reports, with what this library carries into the list first, Xmip's own
//! Reports reading a cluster's file whole, the Security, Resilience and
//! Dependency Reports, each a module of its own (ADR-0072, amendment
//! 2026-12-09), carried once in the process.
//!
//! The runtime cannot hold them itself, since a platform service depends on
//! no technology (`architecture.toml`, repository-model.md section 4), as
//! it cannot gather the technologies' declarations (`catalogue`): this
//! library, the one the surfaces load, links the three modules and hands
//! each to the runtime's one way in, `runtime::report::carry`, after the
//! standard list. The export (`ffi::report`) and the command line's
//! `xmip report` both ask through [`act`], so neither lists without them.

use std::sync::Once;

use runtime::report::{Audited, Unanswered, carry};

/// The runtime's act `act` on `arguments` for a caller with `room` bytes,
/// each probe audited in the audit `audited` makes, once Xmip's own
/// Reports reading a cluster's file whole are carried into its list.
///
/// # Errors
/// As `runtime::report::act` refuses or fails.
pub fn act(
    act: &str,
    arguments: &str,
    room: usize,
    audited: Audited<'_>,
) -> Result<String, Unanswered> {
    carried();
    runtime::report::act(act, arguments, room, audited)
}

/// Carry Xmip's own Reports reading a cluster's file whole into the
/// runtime's list, the first time a process asks; every later call does
/// nothing.
fn carried() {
    static CARRIED: Once = Once::new();
    CARRIED.call_once(|| {
        for whole in [
            report_security::REPORT,
            report_resilience::REPORT,
            report_application_dependency::REPORT,
        ] {
            // Each name is its own and none of the standard list's, so none
            // is refused; the export's test lists them.
            let held = carry(Box::new(whole));
            debug_assert!(held.is_ok(), "{held:?}");
        }
    });
}
