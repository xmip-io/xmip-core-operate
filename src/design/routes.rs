//! A Xmip Application's routes as a graph, the model the designer's Route
//! view draws (ADR-0064): what is there, what connects to what, and what a
//! Subscription may be connected to.
//!
//! Nodes are the Application's Receive Locations, Subscriptions, Work
//! Processes, Send Port Groups and Send Ports; each carries its place along
//! the route, left to right, so a designer lays them out without knowing
//! what any of them is. Edges are what the runtime does: every Receive
//! Location publishes what it receives and every Subscription is asked
//! (`publishes`), a Subscription routes a match to its destination
//! (`routes`), and a Send Port Group gathers its Send Ports (`gathers`).

use expression::OPERATORS;
use route::Subscriber;
use serde::Serialize;

use crate::design::edit::ApplicationEdit;
use crate::design::filter::{self, FilterPart};
use crate::design::keys::keys;
use crate::design::kinds::KINDS;
use configure::application::XmipApplication;
use configure::port::ALLOW_LARGE_MESSAGE;

/// The graph of one Application's routes, and the words its filters use.
#[derive(Clone, Debug, PartialEq, Eq, Serialize)]
pub struct Routes {
    pub application: String,
    /// The title and typed edit for each declaration that only needs a name.
    pub declarations: Vec<(&'static str, ApplicationEdit)>,
    pub nodes: Vec<RouteNode>,
    pub edges: Vec<RouteEdge>,
    /// What is wrong with the design, one sentence each; drawn as it is.
    pub problems: Vec<String>,
    /// The operators a filter row offers: the expression language's own
    /// (`expression::OPERATORS`).
    pub operators: Vec<&'static str>,
    /// The kinds a compared value is read as, [`filter::kinds`].
    pub kinds: Vec<&'static str>,
    /// What a node's [`RouteNode::large`] says, for the tooltip a surface
    /// gives the mark it draws on such a node: the switch's meaning as the
    /// design keys give it ([`large_meaning`]), the words an editor's hover
    /// says it in.
    pub large_meaning: &'static str,
}

/// One thing the Application declares.
#[derive(Clone, Debug, PartialEq, Eq, Serialize)]
pub struct RouteNode {
    /// Unique in the graph; what an edit names it by.
    pub id: String,
    /// `receive-location`, `subscription`, `work-process`, `send-port-group`
    /// or `send-port`.
    pub kind: &'static str,
    /// What a person calls its kind, as a surface draws and lists it
    /// ([`title`]).
    pub title: &'static str,
    pub name: String,
    /// Its place along the route, left to right, from 0.
    pub column: u32,
    /// Whether a Subscription may route here.
    pub target: bool,
    /// Whether it takes large Messages, those over a node's ceiling
    /// (`configure::port::ALLOW_LARGE_MESSAGE`): a Receive Location
    /// switched on at a Receive Port switched on, a Send Port switched on,
    /// a Send Port Group whose every Port is; never a Subscription or a
    /// Work Process.
    pub large: bool,
    /// A Subscription's filter as rows and groups.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub filter: Option<FilterPart>,
    /// A Subscription's filter as the Application writes it: one line of
    /// the expression language, as written.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub summary: Option<String>,
}

/// One connection, by the nodes' ids.
#[derive(Clone, Debug, PartialEq, Eq, Serialize)]
pub struct RouteEdge {
    pub from: String,
    pub to: String,
    /// `publishes`, `routes` or `gathers`.
    pub kind: &'static str,
}

const RECEIVE_LOCATION: &str = "receive-location";
const SUBSCRIPTION: &str = "subscription";
const WORK_PROCESS: &str = "work-process";
const SEND_PORT_GROUP: &str = "send-port-group";
const SEND_PORT: &str = "send-port";

/// The id of the node `kind` names `name` by.
#[must_use]
pub fn node_id(kind: &str, name: &str) -> String {
    format!("{kind}:{name}")
}

/// The id of a Subscription's node, for an edit to name it by.
#[must_use]
pub fn subscription_id(id: &str) -> String {
    node_id(SUBSCRIPTION, id)
}

/// The node a destination is drawn as.
#[must_use]
pub fn destination_id(destination: &Subscriber) -> String {
    let kind = match destination {
        Subscriber::WorkProcess(_) => WORK_PROCESS,
        Subscriber::SendPort(_) => SEND_PORT,
        Subscriber::SendGroup(_) => SEND_PORT_GROUP,
    };
    node_id(kind, destination.name())
}

/// The destination the node `id` is, when a Subscription may route to it
/// and the Application declares it.
#[must_use]
pub fn destination_of(document: &XmipApplication, id: &str) -> Option<Subscriber> {
    let (kind, name) = id.split_once(':')?;
    let destination = match kind {
        WORK_PROCESS => Subscriber::WorkProcess(name.to_string()),
        SEND_PORT => Subscriber::SendPort(name.to_string()),
        SEND_PORT_GROUP => Subscriber::SendGroup(name.to_string()),
        _ => return None,
    };
    document.declares(&destination).then_some(destination)
}

impl RouteNode {
    /// A Subscription still being designed: it routes nowhere yet, or has no
    /// `filter`, or one that does not read.
    pub(crate) fn unfinished(id: &str, filter: Option<&str>) -> Self {
        Self {
            id: subscription_id(id),
            kind: SUBSCRIPTION,
            title: title(SUBSCRIPTION),
            name: id.to_string(),
            column: 1,
            target: false,
            large: false,
            filter: filter.and_then(|filter| filter::structure(filter).ok()),
            summary: filter.map(str::to_string),
        }
    }
}

impl Routes {
    /// The graph of `document`'s routes, drawn whether or not it is sound.
    #[must_use]
    pub fn of(document: &XmipApplication) -> Self {
        let mut nodes = Vec::new();
        let mut edges = Vec::new();

        let plain = |kind: &'static str, name: &str, column: u32, target: bool| RouteNode {
            id: node_id(kind, name),
            kind,
            title: title(kind),
            name: name.to_string(),
            column,
            target,
            large: false,
            filter: None,
            summary: None,
        };
        let taking = |node: RouteNode, large: bool| RouteNode { large, ..node };

        for location in &document.receive_locations {
            let node = plain(RECEIVE_LOCATION, &location.name, 0, false);
            nodes.push(taking(node, document.receives_large(&location.name)));
        }
        for subscription in &document.subscriptions {
            nodes.push(RouteNode {
                filter: Some(filter::rows(&subscription.filter)),
                summary: Some(subscription.filter.text().to_string()),
                ..plain(SUBSCRIPTION, &subscription.id, 1, false)
            });
            for location in &document.receive_locations {
                edges.push(edge(
                    RECEIVE_LOCATION,
                    &location.name,
                    subscription_id(&subscription.id),
                    "publishes",
                ));
            }
            edges.push(RouteEdge {
                from: subscription_id(&subscription.id),
                to: destination_id(&subscription.destination),
                kind: "routes",
            });
        }
        for process in &document.work_processes {
            nodes.push(plain(WORK_PROCESS, &process.name, 2, true));
        }
        for group in &document.send_port_groups {
            let large = document.takes_large(&Subscriber::SendGroup(group.name.clone()));
            nodes.push(taking(plain(SEND_PORT_GROUP, &group.name, 2, true), large));
            for member in &group.send_ports {
                edges.push(edge(
                    SEND_PORT_GROUP,
                    &group.name,
                    node_id(SEND_PORT, member),
                    "gathers",
                ));
            }
        }
        for port in &document.send_ports {
            let node = plain(SEND_PORT, &port.name, 3, true);
            nodes.push(taking(node, port.allow_large_message));
        }

        Self {
            application: document.name.clone(),
            nodes,
            edges,
            declarations: vec![
                (
                    title(RECEIVE_LOCATION),
                    ApplicationEdit::AddReceiveLocation {
                        name: String::new(),
                    },
                ),
                (
                    title(WORK_PROCESS),
                    ApplicationEdit::AddWorkProcess {
                        name: String::new(),
                    },
                ),
                (
                    title(SEND_PORT),
                    ApplicationEdit::AddSendPort {
                        name: String::new(),
                    },
                ),
            ],
            problems: document.problems(),
            operators: OPERATORS.to_vec(),
            kinds: filter::kinds(),
            large_meaning: large_meaning(),
        }
    }
}

/// What it means that a node takes large Messages: the meaning of the
/// switch, `allow_large_message`, as the design keys give it
/// ([`crate::design::keys`], from `configure::port::MEANINGS`).
#[must_use]
pub fn large_meaning() -> &'static str {
    keys()
        .iter()
        .find(|key| key.key == ALLOW_LARGE_MESSAGE)
        .and_then(|key| key.meaning)
        .unwrap_or_default()
}

/// What a person calls a node's `kind`: its title among the designer's
/// kinds ([`KINDS`]), and a Subscription's, which is no artifact kind of
/// its own.
#[must_use]
pub fn title(kind: &str) -> &'static str {
    KINDS
        .iter()
        .find(|(word, _, _)| *word == kind)
        .map_or("Subscription", |(_, title, _)| *title)
}

fn edge(kind: &str, name: &str, to: String, relation: &'static str) -> RouteEdge {
    RouteEdge {
        from: node_id(kind, name),
        to,
        kind: relation,
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use configure::parse_application;

    const ORDERS: &str = r#"name = "Orders"

[[receive_ports]]
name = "Orders"

[[receive_locations]]
name = "OrdersIn"
receive_port = "Orders"
depth = "light"

[[work_processes]]
name = "Approval"

[[send_ports]]
name = "Billing"

[[send_ports]]
name = "Ledger"

[[send_port_groups]]
name = "Books"
send_ports = ["Billing", "Ledger"]

[[subscriptions]]
id = "billing"
destination = { send-port = "Billing" }
filter = 'message.MessageType == "Order"'

[[subscriptions]]
id = "books"
destination = { send-group = "Books" }
filter = "true"
"#;

    #[test]
    fn the_graph_holds_every_part_and_what_routes_where() {
        let routes = Routes::of(&parse_application(ORDERS).expect("parses"));

        assert_eq!(routes.application, "Orders");
        for (label, _) in &routes.declarations {
            assert!(
                routes.nodes.iter().any(|node| node.title == *label),
                "{label}"
            );
        }
        let ids = routes
            .nodes
            .iter()
            .map(|n| n.id.as_str())
            .collect::<Vec<_>>();
        assert_eq!(
            ids,
            [
                "receive-location:OrdersIn",
                "subscription:billing",
                "subscription:books",
                "work-process:Approval",
                "send-port-group:Books",
                "send-port:Billing",
                "send-port:Ledger",
            ]
        );
        let columns = routes.nodes.iter().map(|n| n.column).collect::<Vec<_>>();
        assert_eq!(columns, [0, 1, 1, 2, 2, 3, 3]);
        let titles = routes.nodes.iter().map(|n| n.title).collect::<Vec<_>>();
        assert_eq!(
            titles,
            [
                "Receive Location",
                "Subscription",
                "Subscription",
                "Work Process",
                "Send Port Group",
                "Send Port",
                "Send Port",
            ]
        );

        let said = routes
            .edges
            .iter()
            .map(|e| format!("{} {} {}", e.from, e.kind, e.to))
            .collect::<Vec<_>>();
        assert!(said.contains(&"receive-location:OrdersIn publishes subscription:billing".into()));
        assert!(said.contains(&"subscription:billing routes send-port:Billing".into()));
        assert!(said.contains(&"subscription:books routes send-port-group:Books".into()));
        assert!(said.contains(&"send-port-group:Books gathers send-port:Ledger".into()));
        assert_eq!(said.len(), 6);

        let billing = &routes.nodes[1];
        assert_eq!(
            billing.summary.as_deref(),
            Some("message.MessageType == \"Order\"")
        );
        assert!(billing.filter.is_some());
        assert!(!billing.target && routes.nodes[3].target && routes.nodes[6].target);
        assert_eq!(routes.problems, [] as [String; 0]);
        assert_eq!(routes.operators[0], "==");
        assert_eq!(
            routes.kinds,
            ["text", "integer", "decimal", "boolean", "expression"]
        );
    }

    #[test]
    fn a_node_says_whether_it_takes_large_messages() {
        let switched = ORDERS
            .replace(
                "[[receive_ports]]\nname = \"Orders\"",
                "[[receive_ports]]\nname = \"Orders\"\nallow_large_message = true",
            )
            .replace(
                "depth = \"light\"",
                "depth = \"light\"\nallow_large_message = true",
            )
            .replace(
                "[[send_ports]]\nname = \"Ledger\"",
                "[[send_ports]]\nname = \"Ledger\"\nallow_large_message = true",
            );
        let routes = Routes::of(&parse_application(&switched).expect("parses"));
        let large: Vec<&str> = routes
            .nodes
            .iter()
            .filter(|node| node.large)
            .map(|node| node.id.as_str())
            .collect();
        assert_eq!(large, ["receive-location:OrdersIn", "send-port:Ledger"]);
        let written = serde_json::to_value(&routes.nodes[0]).expect("JSON");
        assert_eq!(written["large"], serde_json::Value::Bool(true));

        let plain = Routes::of(&parse_application(ORDERS).expect("parses"));
        assert!(plain.nodes.iter().all(|node| !node.large));
        // What the mark means, for its tooltip: the switch's meaning, as
        // the keys an editor's hover reads give it.
        assert!(
            plain.large_meaning.contains("large Messages"),
            "{}",
            plain.large_meaning
        );
        assert_eq!(
            plain.large_meaning,
            configure::port::MEANINGS
                .iter()
                .find(|(key, _)| *key == ALLOW_LARGE_MESSAGE)
                .map_or_default(|(_, meaning)| *meaning)
        );
    }

    #[test]
    fn a_node_id_names_a_destination_only_when_it_is_one_and_declared() {
        let document = parse_application(ORDERS).expect("parses");

        assert_eq!(
            destination_of(&document, "work-process:Approval"),
            Some(Subscriber::WorkProcess("Approval".to_string()))
        );
        assert_eq!(destination_of(&document, "send-port:Audit"), None);
        assert_eq!(destination_of(&document, "receive-location:OrdersIn"), None);
        assert_eq!(destination_of(&document, "nonsense"), None);
    }
}
