//! An Event and a filter as `xmip_operate.h` section 11 lays them out,
//! read from a program and written for one: the crossing `ffi/event.rs`'s
//! exports make, and nothing the event crate decides. The header's action
//! and outcome integers are read and written by `crate::wire`. Who
//! subscribes is no argument: the caller this process proves to be
//! (`subscriber`).
//!
//! In `ffi/`, the one folder of this crate that may hold unsafe code
//! (ADR-0050, amendment 2026-11-16): a program's pointers are read here.
#![expect(
    unsafe_code,
    reason = "an Event and a filter are read from the pointers a program lent"
)]

use std::collections::BTreeMap;
use std::path::Path;

use abi::ffi::{Str, status};
use abi::operate::event::{Event as Wire, EventFilter};
use xaudit::program_audit::ProgramAudit;
use xcluster::delivery::subscriber::Subscriber;
use xevent::Event;
use xevent::filter::Filter;

use crate::Refusal;
use crate::ffi::text::{items, scope_text, texts};
use crate::wire::{outcome_of, stage_of, wire_outcome, wire_stage};
use runtime::parties::Parties;

/// The text an Event's identifiers are written as, and its diagnostics as
/// the header's strings, borrowed from the Event `'e`, beside which it is
/// kept.
pub(super) struct Texts<'e> {
    id: String,
    journey: String,
    message: String,
    stream: String,
    party: String,
    diagnostics: Vec<Str<'e>>,
}

/// Where a subscribe's deliveries and refusals are audited, and the filter
/// it asked with, or the status that refuses them.
///
/// # Safety
/// As `xmip_event_subscribe_v1`.
pub(super) unsafe fn asked(
    program: Str<'_>,
    directory: Str<'_>,
    filter: *const EventFilter<'_>,
) -> Result<(ProgramAudit, Filter), i32> {
    // SAFETY: the caller upholds the contract on every string.
    let [program, directory] = unsafe { texts([program, directory]) }.ok_or(status::MALFORMED)?;
    let stated = (!directory.is_empty()).then(|| Path::new(directory));
    // SAFETY: filter is null or readable, per the contract.
    let filter = match unsafe { filter.as_ref() } {
        None => Filter::everything(),
        // SAFETY: a filter's lists and strings hold their stated lengths,
        // per the contract.
        Some(wire) => unsafe { filter_of(wire) }?,
    };
    Ok((crate::ffi::audit::program(program, stated), filter))
}

/// The subscriber a program in this process is, asking for `filter`: the
/// account the operating system says the process runs as, resolved through
/// the Parties of the nodes serving in this process (`Parties::serving`) by
/// the runtime's one rule, `plane::caller::subscriber` — never a Party the
/// program names (the owner, 2026-11-10; ADR-0019, amendment 2026-11-11).
///
/// # Errors
/// [`Refusal::Auth`] with the sentence that refuses it, audited in the
/// program's audit with who asked and what for, as the hub's gate audits
/// its own refusals.
pub(super) fn subscriber(filter: &Filter, audit: &ProgramAudit) -> Result<Subscriber, Refusal> {
    runtime::plane::caller::subscriber(&Parties::serving(), filter, audit).map_err(Refusal::Auth)
}

/// A filter as the event crate reads one.
///
/// # Safety
/// The filter's lists hold their stated lengths and its strings theirs.
#[expect(
    clippy::map_err_ignore,
    reason = "a Party that does not read is answered XMIP_E_MALFORMED alone: the export carries \
              no words"
)]
pub(super) unsafe fn filter_of(wire: &EventFilter<'_>) -> Result<Filter, i32> {
    // SAFETY: `types` holds `types_len` strings per the contract.
    let types = unsafe { items(&wire.types, wire.types_len) };
    // SAFETY: `outcomes` holds `outcomes_len` integers per the contract.
    let outcomes = unsafe { items(&wire.outcomes, wire.outcomes_len) };
    // SAFETY: both strings point at their stated lengths per the contract.
    let [scope, party] = unsafe { texts([wire.scope, wire.party]) }.ok_or(status::MALFORMED)?;
    let mut filter = Filter::everything();
    for kind in types {
        // SAFETY: each type points at its stated length.
        let kind = unsafe { scope_text(*kind) }.ok_or(status::MALFORMED)?;
        filter.types.push(kind.to_string());
    }
    for number in outcomes {
        filter
            .outcomes
            .push(outcome_of(*number).ok_or(status::INVALID)?);
    }
    filter.scope = (!scope.is_empty()).then(|| scope.to_string());
    filter.party = match party {
        "" => None,
        party => Some(party.parse().map_err(|_| status::MALFORMED)?),
    };
    Ok(filter)
}

/// An Event the program raised, as the event crate holds one.
///
/// # Safety
/// The Event's strings and diagnostics hold their stated lengths.
#[expect(
    clippy::map_err_ignore,
    reason = "an Event id that does not read is answered XMIP_E_MALFORMED alone: the export \
              carries no words"
)]
pub(super) unsafe fn event_of<'w>(wire: &Wire<'w>) -> Result<Event, i32> {
    // SAFETY: each string per the contract.
    let text = |value: Str<'w>| unsafe { scope_text(value) }.ok_or(status::MALFORMED);
    let optional =
        |value: Str<'w>| text(value).map(|text| (!text.is_empty()).then(|| text.to_string()));
    let (kind, scope) = (text(wire.kind)?, text(wire.scope)?);
    let stage = stage_of(wire.action).ok_or(status::INVALID)?;
    let ended = outcome_of(wire.outcome).ok_or(status::INVALID)?;
    if kind.is_empty() || scope.is_empty() || !wire.diagnostics_len.is_multiple_of(2) {
        return Err(status::INVALID);
    }
    let mut event = Event::raised(kind, stage, ended, scope);
    let parsed = |value: Str<'w>| -> Result<Option<u128>, i32> {
        optional(value)?
            .map(|text| text.parse::<xcore::EventId>().map(xcore::EventId::value))
            .transpose()
            .map_err(|_| status::MALFORMED)
    };
    if let Some(id) = parsed(wire.id)? {
        event.id = xcore::EventId::new(id);
    }
    if wire.time_unix_nanos != 0 {
        event.time_unix_nanos = i128::from(wire.time_unix_nanos);
    }
    event.journey = parsed(wire.journey)?.map(xcore::XmipJourneyId::new);
    event.message = parsed(wire.message)?.map(xcore::XmipMessageId::new);
    event.stream = parsed(wire.stream)?.map(xcore::XmipStreamId::new);
    event.party = parsed(wire.party)?.map(xcore::PartyId::new);
    event.endpoint = optional(wire.endpoint)?;
    event.module = optional(wire.module)?;
    event.artifact = optional(wire.artifact)?;
    // SAFETY: diagnostics holds diagnostics_len strings per the contract.
    let pairs: &[Str<'w>] = unsafe { items(&wire.diagnostics, wire.diagnostics_len) };
    let mut diagnostics = BTreeMap::new();
    for [name, value] in pairs.as_chunks::<2>().0 {
        diagnostics.insert(text(*name)?.to_string(), text(*value)?.to_string());
    }
    event.diagnostics = diagnostics;
    Ok(event)
}

/// An Event's identifiers as text, and its diagnostics as strings that
/// borrow from it.
pub(super) fn texts_of(event: &Event) -> Texts<'_> {
    let text = |id: Option<String>| id.unwrap_or_default();
    Texts {
        id: event.id.to_string(),
        journey: text(event.journey.map(|id| id.to_string())),
        message: text(event.message.map(|id| id.to_string())),
        stream: text(event.stream.map(|id| id.to_string())),
        party: text(event.party.map(|id| id.to_string())),
        diagnostics: event
            .diagnostics
            .iter()
            .flat_map(|(name, value)| [Str::new(name), Str::new(value)])
            .collect(),
    }
}

/// The header's Event, borrowing from `event` and `texts`.
pub(super) fn view_of<'a>(event: &'a Event, texts: &'a Texts<'a>) -> Wire<'a> {
    let optional = |value: &'a Option<String>| value.as_deref().map_or(Str::empty(), Str::new);
    Wire {
        id: Str::new(&texts.id),
        kind: Str::new(&event.kind),
        time_unix_nanos: i64::try_from(event.time_unix_nanos).unwrap_or(i64::MAX),
        action: wire_stage(event.action),
        outcome: wire_outcome(event.outcome),
        scope: Str::new(&event.scope),
        journey: Str::new(&texts.journey),
        message: Str::new(&texts.message),
        stream: Str::new(&texts.stream),
        endpoint: optional(&event.endpoint),
        module: optional(&event.module),
        artifact: optional(&event.artifact),
        party: Str::new(&texts.party),
        diagnostics: texts.diagnostics.as_ptr(),
        diagnostics_len: texts.diagnostics.len(),
    }
}
