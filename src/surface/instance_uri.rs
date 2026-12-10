//! How every surface names an Instance (`runtime-model.md` section 22;
//! ADR-0066, amendment 2026-12-09): by its complete Xmip URI, every step
//! of it drillable. The owner, 2026-12-09: *A guid does not tell a person
//! what it is. A complete Xmip Uri does, drillable.* Written in ADR-0027's
//! layout of 2026-10-06 (`node::artifact`): the cluster, the node that runs
//! its Definition, the Port a Location belongs to, the Definition by its
//! kind and name, then the Instance by its identifier —
//! `xmip:///<cluster>/node/<node>/SendPort/Billing/SendLocation/BillingHttps/Instance/0198…`.
//!
//! **Each step is a place to drill to**: the cluster, the node, the Port,
//! the Definition, the Instance, each with what it is as its tooltip; a
//! step's URI, as a list's location, chooses every Instance at or beneath
//! it (`super::instance_query`). Each hop of a path names its Definition on
//! the node that took it the same way. The URI replaces the heading of
//! 2026-12-08 — kind, Definition, identifier — which it holds, and whose
//! words its steps' tooltips say. Said here once: `xmip instances` asks it
//! Rust to Rust, and section 29's list carries it to every .NET surface as
//! each list's and each Instance's `uri` and `uri_steps`, and each hop's
//! `uri`.

use node::Scope;
use node::artifact::{self, ArtifactKind};
use node::scope::NODE;
use observe::work_process_instance::{InstanceHop, InstanceKind};
use observe::{WorkProcessInstance, WorkProcessInstances};

/// What a step naming the cluster is, as its `kind` says.
pub const CLUSTER: &str = "cluster";

/// What a kind is called where a person reads it: `Work Process`,
/// `Receive Location`, `Send Location`.
#[must_use]
pub const fn kind_name(kind: InstanceKind) -> &'static str {
    kind.artifact().title()
}

/// What each Instance of a Definition of `kind` is, as the Definition's
/// tooltip says.
const fn meaning(kind: InstanceKind) -> &'static str {
    match kind {
        InstanceKind::WorkProcess => {
            "each Instance a run of it, which keeps its own values and waits for Messages of \
             its key"
        }
        InstanceKind::ReceiveLocation => "each Instance a Message it received and published",
        InstanceKind::SendLocation => {
            "each Instance a Message it sent or tried for its Send Port, on its Journey: the \
             Location that sent it after any failover"
        }
    }
}

/// What an Instance of `kind` is identified by.
const fn identified(kind: InstanceKind) -> &'static str {
    match kind {
        InstanceKind::WorkProcess => "the Journey of the Message that started it",
        InstanceKind::ReceiveLocation => "the Message received",
        InstanceKind::SendLocation => "the Journey it was sent on",
    }
}

/// One step of a URI, as a person drills it.
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct UriStep {
    /// What it names: [`CLUSTER`], [`NODE`], or an artifact kind's segment
    /// word, `WorkProcess`.
    pub kind: String,
    /// Its segments as a person reads them, its name as configured:
    /// `node/<node>`, `WorkProcess/Order in parts`.
    pub shown: String,
    /// The URI up to and including it: where a drill on it stands.
    pub uri: String,
    /// What it is and what lies beneath it: its tooltip.
    pub title: String,
}

/// A complete Xmip URI and the steps a person drills it by, top first.
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct InstanceUri {
    /// The URI, each name percent-encoded as a segment holds it.
    pub uri: String,
    pub steps: Vec<UriStep>,
}

impl InstanceUri {
    /// The URI of the Definition `list` lists, on the node that runs it.
    #[must_use]
    pub fn definition(list: &WorkProcessInstances) -> Self {
        Self::of(defined(
            &list.node,
            list.kind,
            &list.port,
            &list.work_process,
        ))
    }

    /// The URI of `one`, an Instance of the Definition `list` lists.
    #[must_use]
    pub fn listed(list: &WorkProcessInstances, one: &WorkProcessInstance) -> Self {
        let mut steps = defined(&list.node, list.kind, &list.port, &list.work_process);
        let title = format!(
            "The Instance {}: its identifier, {}",
            one.instance,
            identified(list.kind)
        );
        let instance = step(&steps, ArtifactKind::Instance, &one.instance, title);
        steps.push(instance);
        Self::of(steps)
    }

    fn of(steps: Vec<UriStep>) -> Self {
        Self {
            uri: steps
                .last()
                .map(|last| last.uri.clone())
                .unwrap_or_default(),
            steps,
        }
    }

    /// The URI without its node: the same artifact on every node of the
    /// cluster running it (ADR-0027, amendment 2026-10-06); the URI itself
    /// where it names no node.
    #[must_use]
    pub fn across(&self) -> String {
        match self.steps.as_slice() {
            [cluster, node, ..] if node.kind == NODE => {
                format!("{}{}", cluster.uri, &self.uri[node.uri.len()..])
            }
            _ => self.uri.clone(),
        }
    }
}

/// The URI of the Definition `hop` names, on the node that took it: a
/// Location beneath its Port where the hop names one.
#[must_use]
pub fn hop(hop: &InstanceHop) -> String {
    let kind = match hop.step.as_str() {
        "received" => InstanceKind::ReceiveLocation,
        "work-processed" => InstanceKind::WorkProcess,
        "sent" => InstanceKind::SendLocation,
        _ => return hop.node.clone(),
    };
    InstanceUri::of(defined(&hop.node, kind, &hop.port, &hop.definition)).uri
}

/// The steps of the Definition of `kind` called `name` on the node at
/// `node`, beneath its Port `port` where it names one.
fn defined(node: &str, kind: InstanceKind, port: &str, name: &str) -> Vec<UriStep> {
    let mut steps = above(node);
    let on = Scope::new(node).node().unwrap_or(node).to_string();
    if let (Some(beneath), false) = (kind.port(), port.is_empty()) {
        let title = match kind {
            InstanceKind::ReceiveLocation => format!(
                "The Receive Port {port}, its Receive Location's: every Instance of its \
                 Receive Locations on {on}"
            ),
            _ => format!(
                "The Send Port {port}, which its Send Location sends for: every Instance of \
                 its Send Locations on {on}"
            ),
        };
        let port = step(&steps, beneath, port, title);
        steps.push(port);
    }
    let title = format!(
        "The {} {name}, by its configured name: {}",
        kind_name(kind),
        meaning(kind)
    );
    let definition = step(&steps, kind.artifact(), name, title);
    steps.push(definition);
    steps
}

/// The cluster and the node `node` names, each a step.
fn above(node: &str) -> Vec<UriStep> {
    let scope = Scope::new(node);
    let Some(cluster) = scope.segments().next() else {
        return Vec::new();
    };
    let cluster_uri = format!("xmip:///{cluster}");
    let mut steps = vec![UriStep {
        kind: CLUSTER.to_string(),
        shown: cluster.to_string(),
        uri: cluster_uri.clone(),
        title: format!("The cluster {cluster}: every Instance in it"),
    }];
    if let Some(name) = scope.node() {
        steps.push(UriStep {
            kind: NODE.to_string(),
            shown: format!("{NODE}/{name}"),
            uri: format!("{cluster_uri}/{NODE}/{name}"),
            title: format!("The node {name}: every Instance on it"),
        });
    }
    steps
}

/// The artifact of `kind` called `name` beneath the last of `steps`.
fn step(steps: &[UriStep], kind: ArtifactKind, name: &str, title: String) -> UriStep {
    let at = steps.last().map_or("xmip://", |last| last.uri.as_str());
    UriStep {
        kind: kind.word().to_string(),
        shown: format!("{}/{name}", kind.word()),
        uri: artifact::beneath(at, kind, name),
        title,
    }
}

#[cfg(test)]
mod tests {
    use configure::fixture::test_cluster;

    use super::*;

    fn list(kind: InstanceKind, name: &str, port: &str) -> WorkProcessInstances {
        WorkProcessInstances {
            node: test_cluster().node_scope(1),
            kind,
            work_process: name.to_string(),
            port: port.to_string(),
            ..WorkProcessInstances::default()
        }
    }

    fn one(id: &str) -> WorkProcessInstance {
        WorkProcessInstance {
            instance: id.to_string(),
            ..WorkProcessInstance::default()
        }
    }

    #[test]
    fn an_instance_is_named_by_its_cluster_node_definition_and_identifier() {
        let cluster = test_cluster();
        let (root, node) = (cluster.scope(), cluster.node_scope(1));
        let name = &cluster.node(1).name;
        let list = list(InstanceKind::WorkProcess, "Order in parts", "");
        let uri = InstanceUri::listed(&list, &one("0198-a"));
        assert_eq!(
            uri.uri,
            format!("{node}/WorkProcess/Order%20in%20parts/Instance/0198-a")
        );
        let shown: Vec<&str> = uri.steps.iter().map(|step| step.shown.as_str()).collect();
        assert_eq!(
            shown,
            [
                cluster.name.clone(),
                format!("node/{name}"),
                "WorkProcess/Order in parts".to_string(),
                "Instance/0198-a".to_string(),
            ]
        );
        let kinds: Vec<&str> = uri.steps.iter().map(|step| step.kind.as_str()).collect();
        assert_eq!(kinds, [CLUSTER, NODE, "WorkProcess", "Instance"]);
        assert_eq!(uri.steps[0].uri, root);
        assert_eq!(uri.steps[1].uri, node);
        for pair in uri.steps.windows(2) {
            assert!(
                Scope::new(&pair[0].uri).contains(Scope::new(&pair[1].uri)),
                "each step beneath the one before: {pair:?}"
            );
        }
        assert!(
            uri.steps[2]
                .title
                .starts_with("The Work Process Order in parts, by its")
        );
        assert!(
            uri.steps[3]
                .title
                .ends_with("the Journey of the Message that started it"),
            "{}",
            uri.steps[3].title
        );
        assert_eq!(
            uri.across(),
            format!("{root}/WorkProcess/Order%20in%20parts/Instance/0198-a")
        );
    }

    #[test]
    fn a_location_sits_beneath_its_port_and_a_hop_names_its_definition() {
        let node = test_cluster().node_scope(1);
        let received = InstanceUri::listed(
            &list(InstanceKind::ReceiveLocation, "OrdersIn", "Orders"),
            &one("m"),
        );
        assert_eq!(
            received.uri,
            format!("{node}/ReceivePort/Orders/ReceiveLocation/OrdersIn/Instance/m")
        );
        assert!(received.steps[4].title.ends_with("the Message received"));
        let sent =
            InstanceUri::definition(&list(InstanceKind::SendLocation, "BillingHttps", "Billing"));
        assert_eq!(
            sent.uri,
            format!("{node}/SendPort/Billing/SendLocation/BillingHttps")
        );
        assert!(sent.steps[2].title.starts_with("The Send Port Billing"));
        let unported = InstanceUri::definition(&list(InstanceKind::ReceiveLocation, "Loose", ""));
        assert_eq!(
            unported.uri,
            format!("{node}/ReceiveLocation/Loose"),
            "no Port, none named"
        );
        assert_eq!(
            kind_name(InstanceKind::SendLocation),
            "Send Location",
            "the words a person reads the kind by"
        );

        let hopped = |step: &str, definition: &str, port: &str| {
            hop(&InstanceHop {
                step: step.to_string(),
                node: node.clone(),
                definition: definition.to_string(),
                port: port.to_string(),
                ..InstanceHop::default()
            })
        };
        assert_eq!(hopped("sent", "BillingHttps", "Billing"), sent.uri);
        assert_eq!(
            hopped("received", "OrdersIn", "Orders"),
            format!("{node}/ReceivePort/Orders/ReceiveLocation/OrdersIn")
        );
        assert_eq!(
            hopped("work-processed", "Order in parts", ""),
            format!("{node}/WorkProcess/Order%20in%20parts")
        );
    }
}
