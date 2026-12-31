//! A list as a surface hands it to `xmip_list_query_v1`: its section's JSON,
//! each entry an object with the members a query reads. A surface may hand
//! the section's whole JSON, so a member no query reads is passed over; one
//! left out is empty, as a surface writes only what its query reads.

use observe::{EventSubscription, PauseState, Subscription, Unheard, XmipDeadMessage};
use serde::Deserialize;
use serde_json::Value;

/// The lists of sections 14, 15 and 16, each under its own key.
#[derive(Default, Deserialize)]
#[serde(default)]
pub(super) struct Listed {
    pub(super) subscriptions: Vec<SubscriptionEntry>,
    pub(super) event_subscriptions: Vec<EventSubscriptionEntry>,
    pub(super) unheard: Vec<UnheardEntry>,
    pub(super) dead_messages: Vec<XmipDeadMessageEntry>,
    /// Each read on its own, so one that does not read keeps its place.
    pub(super) work_process_instances: Vec<Value>,
    pub(super) process_populations: Vec<observe::process_lifecycle::ProcessPopulation>,
}

/// A Subscription as section 14's JSON writes it.
#[derive(Default, Deserialize)]
#[serde(default)]
pub(super) struct SubscriptionEntry {
    node: String,
    name: String,
    application: String,
    filter: String,
    destination: String,
    send_ports: Vec<String>,
    destination_nodes: Option<Vec<String>>,
    file: String,
    configuration: String,
    state: String,
    by: String,
    picked_up: u64,
    payload_bytes: Option<u64>,
    held: u64,
    since_unix_nanos: i64,
}

impl From<SubscriptionEntry> for Subscription {
    fn from(entry: SubscriptionEntry) -> Self {
        Self {
            node: entry.node,
            name: entry.name,
            application: entry.application,
            filter: entry.filter,
            destination: entry.destination,
            send_ports: entry.send_ports,
            destination_nodes: entry.destination_nodes,
            file: entry.file,
            configuration: entry.configuration,
            state: PauseState::read(&entry.state),
            by: entry.by,
            picked_up: entry.picked_up,
            payload_bytes: entry.payload_bytes,
            held: entry.held,
            since_unix_nanos: entry.since_unix_nanos,
        }
    }
}

/// An Event subscription as section 15's JSON writes it.
#[derive(Default, Deserialize)]
#[serde(default)]
pub(super) struct EventSubscriptionEntry {
    node: String,
    id: u64,
    subscriber: String,
    party: String,
    action: String,
    scope: String,
    state: String,
    queued: u64,
    capacity: u64,
    delivered: u64,
    missed: u64,
    since_unix_nanos: i64,
}

impl From<EventSubscriptionEntry> for EventSubscription {
    fn from(entry: EventSubscriptionEntry) -> Self {
        Self {
            node: entry.node,
            id: entry.id,
            subscriber: entry.subscriber,
            party: entry.party,
            action: entry.action,
            scope: entry.scope,
            state: PauseState::read(&entry.state),
            queued: entry.queued,
            capacity: entry.capacity,
            delivered: entry.delivered,
            missed: entry.missed,
            since_unix_nanos: entry.since_unix_nanos,
        }
    }
}

/// A Dead Message Queue entry as section 16's JSON writes it: each pair up
/// to two texts, since a surface that orders by how many there are writes
/// each pair empty.
#[derive(Default, Deserialize)]
#[serde(default)]
pub(super) struct XmipDeadMessageEntry {
    node: String,
    message: String,
    sequence: u64,
    location: String,
    received_unix_nanos: i64,
    validation: Vec<Vec<String>>,
    promoted: Vec<Vec<String>>,
    declines: Vec<Vec<String>>,
}

impl From<XmipDeadMessageEntry> for XmipDeadMessage {
    fn from(entry: XmipDeadMessageEntry) -> Self {
        let pairs = |pairs: Vec<Vec<String>>| -> Vec<[String; 2]> {
            pairs
                .into_iter()
                .map(|pair| {
                    let mut texts = pair.into_iter();
                    [
                        texts.next().unwrap_or_default(),
                        texts.next().unwrap_or_default(),
                    ]
                })
                .collect()
        };
        Self {
            node: entry.node,
            message: entry.message,
            sequence: entry.sequence,
            location: entry.location,
            received_unix_nanos: entry.received_unix_nanos,
            validation: pairs(entry.validation),
            promoted: pairs(entry.promoted),
            declines: pairs(entry.declines),
        }
    }
}

/// A member not heard, as section 15's JSON writes it.
#[derive(Default, Deserialize)]
#[serde(default)]
pub(super) struct UnheardEntry {
    by: String,
    node: String,
    since_unix_nanos: i64,
    why: String,
}

impl From<UnheardEntry> for Unheard {
    fn from(entry: UnheardEntry) -> Self {
        Self {
            by: entry.by,
            node: entry.node,
            since_unix_nanos: entry.since_unix_nanos,
            why: entry.why,
        }
    }
}
