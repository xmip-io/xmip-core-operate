//! What this library lists in `xmip_operate.h` section 25: Xmip's own
//! Reports, composed above them and carried into the runtime's list once
//! in the process, before an export reads it (ADR-0072, amendments
//! 2026-11-10, 2026-11-12 and 2026-12-09).
//!
//! Each Report built is a module of its own beneath `xmip-core-report`, a
//! technology of it in the manifest, and a platform service depends on no
//! technology, so the runtime cannot list them (`architecture.toml`); this
//! library, the one every surface loads and the command line links, holds
//! Xmip's own list and hands each Report to the runtime's one way in,
//! `runtime::report::carry`, through the capability's seam,
//! `report::Report`. An entry a reader of its own presents, or one not
//! built yet, is declared by its name alone (`report::Listed`). What an
//! operator or an auditor asks, never a second copy of a view.

use std::sync::Once;

use abi::operate::{audit, dead_message};
use report::{Data, Listed, RegulationReport, Report};
use report_capacity::CapacityReport;
use report_expiring::ExpiringReport;
use report_parties::PartiesReport;
use report_throughput::ThroughputReport;

/// Xmip's own Reports of data that already exists, in the order the list
/// shows them: the two a reader of its own presents, then those section 25
/// reads itself, as no view presents them — the first two what the
/// running node publishes now, the last two its configuration.
const QUICK: [Listed; 6] = [
    Listed {
        name: "Audit",
        covers: "What every Xmip program recorded, with each record's severity (information, \
                 warning or error), action and phase, over a time range.",
        data: Data::Existing(Some(audit::AUDIT_READ_ENTRYPOINT)),
    },
    // The abbreviation the bar shows beside the whole name, so a novice reads
    // that they are the same (ADR-0072, amendment 2026-12-08).
    Listed {
        name: "Dead Message Queue (DMQ)",
        covers: "The Messages no Subscription matched, kept in each node's Dead Message Queue.",
        data: Data::Existing(Some(dead_message::DEAD_MESSAGES_ENTRYPOINT)),
    },
    Listed {
        name: report_throughput::NAME,
        covers: report_throughput::COVERS,
        data: Data::Read(&ThroughputReport),
    },
    Listed {
        name: report_capacity::NAME,
        covers: report_capacity::COVERS,
        data: Data::Read(&CapacityReport),
    },
    Listed {
        name: report_expiring::NAME,
        covers: report_expiring::COVERS,
        data: Data::Read(&ExpiringReport),
    },
    Listed {
        name: report_parties::NAME,
        covers: report_parties::COVERS,
        data: Data::Read(&PartiesReport),
    },
];

/// Xmip's own Reports a Quest probes for after the Regulation Report, in
/// the order the list shows them: none built yet. Security takes in each
/// identity context and the isolation rules evaluated on it (ADR-0022
/// clause 5); Resilience what Redundancy and Fail Over were named for; the
/// Dependency Quest every gap per integration (ADR-0072, amendment
/// 2026-11-11), what Sanity was named for.
const QUESTS: [Listed; 4] = [
    Listed {
        name: "Firewall",
        covers: "Every TCP and UDP port, every path a file-based Location touches and every \
                 protocol a node opens or reaches, inbound and outbound.",
        data: Data::Quest(None),
    },
    Listed {
        name: "Security",
        covers: "Every identity context, its class and where it runs, and every isolation \
                 rule evaluated on it with its result.",
        data: Data::Quest(None),
    },
    Listed {
        name: "Resilience",
        covers: "Every single point of failure, each standby's lag behind its primary, and \
                 what a failover would lose.",
        data: Data::Quest(None),
    },
    Listed {
        name: "Dependency",
        covers: "How each integration is connected within Xmip, and every gap in it with the \
                 action that closes it.",
        data: Data::Quest(None),
    },
];

/// Xmip's own, in the order the list shows them: the quick ones, then the
/// Regulation Report, then the other Quests.
#[must_use]
pub fn own() -> Vec<Box<dyn Report>> {
    let listed = |listed: &Listed| Box::new(*listed) as Box<dyn Report>;
    let mut own: Vec<Box<dyn Report>> = QUICK.iter().map(listed).collect();
    own.push(Box::new(RegulationReport::default()));
    own.extend(QUESTS.iter().map(listed));
    own
}

/// Carry Xmip's own into the runtime's list, the first time a process
/// asks; every later call does nothing. Each export of section 25 and
/// `xmip report` ask before they act, so Xmip's own come first.
pub fn carried() {
    static CARRIED: Once = Once::new();
    CARRIED.call_once(|| {
        for report in own() {
            #[expect(
                clippy::let_underscore_must_use,
                reason = "refused only where a module carried one of its name first: the \
                          module's stands, as a second of one name never does"
            )]
            let _ = runtime::report::carry(report);
        }
    });
}

#[cfg(test)]
mod tests;
