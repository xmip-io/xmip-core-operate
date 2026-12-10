//! What a read publication holds, laid out as the header's values when a
//! surface asks for them: each string borrowed from what it was read into,
//! so a handle keeps the publication alone and no view of itself. A curve's
//! points and the operator table's records are laid out by the same two.

use abi::ffi::Str;
use abi::operate::publication::{TopologyLink as Link, TopologyNode as Node};
use abi::operate::{HealthEntry, Measurement};
use observe::topology::{TopologyLink, TopologyNode};
use observe::{Count, HealthRecord};

use crate::wire::{wire_counted, wire_health, wire_kind, wire_origin, wire_pattern, wire_relation};

/// A health record as the header's, borrowing its texts from `record`.
pub(crate) fn record(record: &HealthRecord) -> HealthEntry<'_> {
    HealthEntry {
        scope: Str::new(&record.scope),
        health: wire_health(record.health),
        severity: record.severity,
        evidence: Str::new(&record.evidence),
        observed_unix_nanos: record.observed_unix_nanos,
    }
}

/// A count as the header's measurement, borrowing its scope from `count`:
/// a publication's and a curve's alike.
pub(crate) fn measurement(count: &Count) -> Measurement<'_> {
    Measurement {
        scope: Str::new(&count.scope),
        counted: wire_counted(count.counted),
        value: count.value,
        window_start_unix_nanos: count.window_start_unix_nanos,
        window_end_unix_nanos: count.window_end_unix_nanos,
        observed_unix_nanos: count.observed_unix_nanos,
    }
}

/// A drawn node as the header's, borrowing its texts from `node`.
pub(super) fn node(node: &TopologyNode) -> Node<'_> {
    Node {
        id: Str::new(&node.id),
        parent: Str::new(&node.parent),
        label: Str::new(&node.label),
        kind: wire_kind(node.kind),
        scope: Str::new(&node.scope),
        health: wire_health(node.state),
        origin: wire_origin(node.origin),
        load: node.load,
        activity: node.activity,
        evidence: Str::new(&node.evidence),
        roles: Str::new(&node.roles),
        place: node
            .place
            .map_or(-1, |at| i32::try_from(at).unwrap_or(i32::MAX)),
        standing: node.standing.map_or(Str::empty(), |at| Str::new(at.name())),
    }
}

/// A drawn link as the header's, borrowing its texts from `link`.
pub(super) fn link(link: &TopologyLink) -> Link<'_> {
    Link {
        id: Str::new(&link.id),
        from: Str::new(&link.from),
        to: Str::new(&link.to),
        pattern: wire_pattern(link.pattern),
        origin: wire_origin(link.origin),
        relation: wire_relation(link.relation),
        protocol: Str::new(&link.protocol),
        health: wire_health(link.state),
        volume: link.volume,
        rate: link.rate,
        latency_ms: link.latency_ms,
        progress: link.progress,
        attempts: link.attempts,
        evidence: Str::new(&link.evidence),
    }
}
