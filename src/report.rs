//! What this library carries into the runtime's list of Reports: Xmip's
//! own Reports reading a cluster's file whole, the Security, Resilience and
//! Dependency Reports, each a module of its own (ADR-0072, amendment
//! 2026-12-09), carried once in the process, before section 25 or a
//! surface's command reads the list.
//!
//! The runtime cannot hold them itself, since a platform service depends on
//! no technology (`architecture.toml`, repository-model.md section 4), as
//! it cannot gather the technologies' declarations (`catalogue`): this
//! library, the one the surfaces load, links the three modules and hands
//! each to the runtime's one way in, `runtime::report::carry`, after the
//! standard list.

use std::sync::Once;

use runtime::report::carry;

/// Carry Xmip's own Reports reading a cluster's file whole into the
/// runtime's list, the first time a process asks; every later call does
/// nothing.
pub fn carried() {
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
