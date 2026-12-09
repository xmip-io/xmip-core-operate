//! What this library lists in `xmip_operate.h` section 25 beyond the
//! runtime's: Xmip's own Reports reading a cluster's file whole, the
//! Security, Resilience and Dependency Reports, carried into the runtime's
//! list once in the process, before an act reads it (ADR-0072, amendment
//! 2026-12-09).
//!
//! Each is a module of its own beneath `xmip-core-report`, a technology of
//! it in the manifest, and a platform service depends on no technology, so
//! the runtime cannot list them (`architecture.toml`, repository-model.md
//! section 4); this library, the one every surface loads and the command
//! line links, hands each to the runtime's one way in,
//! `runtime::report::carry`. The export (`ffi::report`) and `xmip report`
//! both act through [`act`], so neither lists without them.

use std::sync::Once;

use runtime::report::{Audited, Unanswered};

/// The runtime's act `act` on `arguments` for a caller with `room` bytes,
/// each probe audited in the audit `audited` makes, once Xmip's own are
/// carried into its list.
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

/// Carry Xmip's own into the runtime's list, the first time a process
/// asks; every later call does nothing.
pub fn carried() {
    static CARRIED: Once = Once::new();
    CARRIED.call_once(|| {
        for report in [
            report_security::REPORT,
            report_resilience::REPORT,
            report_application_dependency::REPORT,
        ] {
            // Refused only where a module carried one of its name first:
            // the module's stands, as a second of one name never does.
            let _refused = runtime::report::carry(Box::new(report));
        }
    });
}
