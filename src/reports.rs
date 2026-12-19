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
//!
//! The Regulation Report offers every regulation, each a module of its
//! own, a technology of xmip-core-report, which names none ([`regulations`];
//! ADR-0072, amendment 2026-12-09). The owner, 2026-12-09: *Prefer repos,
//! modules instead of baking things into an existing module or repo where
//! functionality, enums or objects do not belong*, and of moving the first
//! six out of xmip-core-report: *Sort it*. A module adds a regulation later
//! through the runtime's seam, `runtime::report::regulate`.

use std::sync::Once;

use abi::operate::{audit, dead_message};
use report::{Data, Listed, Regulation, RegulationReport, Regulations, Report};
use report_capacity::CapacityReport;
use report_expiring::ExpiringReport;
use report_firewall::FirewallReport;
use report_parties::PartiesReport;
use report_throughput::ThroughputReport;

/// Xmip's own Reports of data that already exists, in composition order:
/// the two a reader of its own presents, then those section 25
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

/// Xmip's own Reports a Quest probes for after the Regulation and the
/// Permission, Firewall & Proxy Reports, in composition order: the three
/// reading a cluster's file whole (ADR-0072, amendment 2026-12-09),
/// Security, taking in each identity context and the isolation rules
/// evaluated on it (ADR-0022 clause 5), Resilience, what Redundancy and
/// Fail Over were named for, and Dependency, every gap per integration
/// (amendment 2026-11-11), what Sanity was named for.
const QUESTS: [Listed; 3] = [
    Listed {
        name: report_security::NAME,
        covers: report_security::COVERS,
        data: Data::Quest(Some(&report_security::REPORT)),
    },
    Listed {
        name: report_resilience::NAME,
        covers: report_resilience::COVERS,
        data: Data::Quest(Some(&report_resilience::REPORT)),
    },
    Listed {
        name: report_application_dependency::NAME,
        covers: report_application_dependency::COVERS,
        data: Data::Quest(Some(&report_application_dependency::REPORT)),
    },
];

/// Every regulation the Regulation Report offers, in the order every
/// surface offers them: the first six, GDPR, PDL, the CLOUD Act,
/// e-Evidence, the Data Act and the AI Act (ADR-0072, amendment
/// 2026-12-08); then the laws that reach what a provider holds, the
/// European Union's and Sweden's (amendment 2026-12-09).
#[must_use]
pub fn regulations() -> Regulations {
    let each: [Box<dyn Regulation>; 23] = [
        Box::new(report_gdpr::Gdpr),
        Box::new(report_pdl::Pdl),
        Box::new(report_cloud_act::CloudAct),
        Box::new(report_e_evidence::EEvidence),
        Box::new(report_data_act::DataAct),
        Box::new(report_ai_act::AiAct),
        Box::new(report_fisa_702::Fisa702),
        Box::new(report_fisa::Fisa),
        Box::new(report_executive_order_12333::ExecutiveOrder12333),
        Box::new(report_national_security_letter::NationalSecurityLetter),
        Box::new(report_investigatory_powers_act::InvestigatoryPowersAct),
        Box::new(report_national_intelligence_law::NationalIntelligenceLaw),
        Box::new(report_yarovaya_law::YarovayaLaw),
        Box::new(report_assistance_and_access_act::AssistanceAndAccessAct),
        Box::new(report_information_technology_act::InformationTechnologyAct),
        Box::new(report_nis2::Nis2),
        Box::new(report_dora::Dora),
        Box::new(report_eidas::Eidas),
        Box::new(report_ehds::Ehds),
        Box::new(report_euci::Euci),
        Box::new(report_protective_security_act::ProtectiveSecurityAct),
        Box::new(report_ksf::Ksf),
        Box::new(report_accounting_act::AccountingAct),
    ];
    let mut regulations = Regulations::default();
    for regulation in each {
        // Each module names its regulation its own way, and a name taken
        // twice is left out: the exports' test holds every one offered once.
        let _refused = regulations.hold(regulation);
    }
    regulations
}

/// Xmip's own, in composition order: the quick ones, then the
/// Regulation Report over [`regulations`] and the Permission, Firewall & Proxy Report
/// (ADR-0072, amendments 2026-12-08 and 2026-12-10), then the other Quests.
/// The shared listing answer orders these alphabetically by name.
#[must_use]
pub fn own() -> Vec<Box<dyn Report>> {
    let listed = |listed: &Listed| Box::new(*listed) as Box<dyn Report>;
    let mut own: Vec<Box<dyn Report>> = QUICK.iter().map(listed).collect();
    own.push(Box::new(RegulationReport::new(regulations())));
    own.push(Box::new(FirewallReport));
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
