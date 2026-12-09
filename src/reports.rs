//! What this library carries to the runtime's one list of Reports, once in
//! the process, before an export or the command line reads it: every
//! regulation the Regulation Report offers, each a module of its own
//! ([`regulated`]; ADR-0072, amendment 2026-12-09).
//!
//! The owner, 2026-12-09: *Prefer repos, modules instead of baking things
//! into an existing module or repo where functionality, enums or objects
//! do not belong*, and of moving the first six out of xmip-core-report:
//! *Sort it*. So each regulation is a technology of xmip-core-report, a
//! repository of its own, and xmip-core-report names none. The runtime
//! cannot link them, since a platform service depends on no technology
//! (`architecture.toml`); this library, the one every surface loads and the
//! command line calls, links each and hands it to the runtime's one way in,
//! `runtime::report::regulate`, as [`crate::catalogue`] carries each
//! technology's declaration. From then on the Regulation Report offers it,
//! on every surface, in the order handed in here.

use std::sync::Once;

use runtime::report::regulate;

/// Carry every regulation module's regulation, in the order every surface
/// offers them — the first six, GDPR, PDL, the CLOUD Act, e-Evidence, the
/// Data Act and the AI Act (ADR-0072, amendment 2026-12-08); then the laws
/// that reach what a provider holds, the European Union's and Sweden's —
/// the first time a process asks; every later call does nothing.
pub fn regulated() {
    static REGULATED: Once = Once::new();
    REGULATED.call_once(|| {
        let refused: Vec<String> = [
            regulate(Box::new(report_gdpr::Gdpr)),
            regulate(Box::new(report_pdl::Pdl)),
            regulate(Box::new(report_cloud_act::CloudAct)),
            regulate(Box::new(report_e_evidence::EEvidence)),
            regulate(Box::new(report_data_act::DataAct)),
            regulate(Box::new(report_ai_act::AiAct)),
            regulate(Box::new(report_fisa_702::Fisa702)),
            regulate(Box::new(report_fisa::Fisa)),
            regulate(Box::new(report_executive_order_12333::ExecutiveOrder12333)),
            regulate(Box::new(
                report_national_security_letter::NationalSecurityLetter,
            )),
            regulate(Box::new(
                report_investigatory_powers_act::InvestigatoryPowersAct,
            )),
            regulate(Box::new(
                report_national_intelligence_law::NationalIntelligenceLaw,
            )),
            regulate(Box::new(report_yarovaya_law::YarovayaLaw)),
            regulate(Box::new(
                report_assistance_and_access_act::AssistanceAndAccessAct,
            )),
            regulate(Box::new(
                report_information_technology_act::InformationTechnologyAct,
            )),
            regulate(Box::new(report_nis2::Nis2)),
            regulate(Box::new(report_dora::Dora)),
            regulate(Box::new(report_eidas::Eidas)),
            regulate(Box::new(report_ehds::Ehds)),
            regulate(Box::new(report_euci::Euci)),
            regulate(Box::new(
                report_protective_security_act::ProtectiveSecurityAct,
            )),
            regulate(Box::new(report_ksf::Ksf)),
            regulate(Box::new(report_accounting_act::AccountingAct)),
        ]
        .into_iter()
        .filter_map(Result::err)
        .collect();
        // Each module names its regulation its own way, and a name taken
        // twice is left out: the exports' test holds every one offered once.
        debug_assert!(refused.is_empty(), "{refused:?}");
    });
}
