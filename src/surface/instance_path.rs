//! How every surface says where an Instance's Messages went
//! (`runtime-model.md` section 22; ADR-0066, amendment 2026-12-09; open
//! problem 445): its path, each step's node by its name, oldest first —
//! `RX1 › WP1 › TX3` — and beside it, as its tooltip, each step in words —
//! `received at OrdersIn on RX1 › work-processed by Order in parts on WP1 ›
//! sent by Billing through BillingHttps on TX3`, a send by its Send Port and
//! the Send Location it went out through. The owner, 2026-12-08, of the
//! count of turns it replaces: *jumps between processes or nodes is
//! instructive. The number presented now is uninformative*. Said here once:
//! `xmip instances` asks it Rust to Rust, and section 29's list carries it
//! to every .NET surface as each Instance's `path_shown` and `path_title`,
//! and each step's words as its `said`.

use node::Scope;
use observe::work_process_instance::InstanceHop;

/// What stands between two steps of a path.
pub const BETWEEN: &str = " › ";

/// What a path says where none of its Messages' steps is kept yet.
pub const NO_STEP: &str = "No step of its Messages is kept yet.";

/// An Instance's path as a surface shows it, and the tooltip beside it: a
/// text surface, which has none, lists the steps beneath it.
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct InstancePath {
    /// Each step's node, by its name, joined by [`BETWEEN`]; empty where no
    /// step is kept.
    pub shown: String,
    /// Each step in words, joined by [`BETWEEN`]; [`NO_STEP`] where none is.
    pub title: String,
}

impl InstancePath {
    /// The path `hops` says.
    #[must_use]
    pub fn of(hops: &[InstanceHop]) -> Self {
        if hops.is_empty() {
            return Self {
                shown: String::new(),
                title: NO_STEP.to_string(),
            };
        }
        let join = |each: &dyn Fn(&InstanceHop) -> String| {
            hops.iter().map(each).collect::<Vec<_>>().join(BETWEEN)
        };
        Self {
            shown: join(&|hop| node_name(hop).to_string()),
            title: join(&said),
        }
    }
}

/// The name of the node that took `hop`: the last part of its scope, or the
/// scope whole where it names no node.
#[must_use]
pub fn node_name(hop: &InstanceHop) -> &str {
    Scope::new(&hop.node).node().unwrap_or(&hop.node)
}

/// `hop` in words: what the step was, the Definition that took it — a send
/// by its Send Port, through its Send Location — and the node it took it
/// on.
#[must_use]
pub fn said(hop: &InstanceHop) -> String {
    let node = node_name(hop);
    let definition = &hop.definition;
    match hop.step.as_str() {
        "received" => format!("received at {definition} on {node}"),
        "work-processed" => format!("work-processed by {definition} on {node}"),
        "sent" if !hop.port.is_empty() => {
            format!("sent by {} through {definition} on {node}", hop.port)
        }
        "sent" => format!("sent by {definition} on {node}"),
        step => format!("{step} by {definition} on {node}"),
    }
}

#[cfg(test)]
mod tests {
    use configure::fixture::test_cluster;

    use super::*;

    /// The step `step` of the Definition `definition` on the test cluster's
    /// node at `place`; a send for the Send Port Billing.
    fn hop(step: &str, place: usize, definition: &str) -> InstanceHop {
        InstanceHop {
            step: step.to_string(),
            node: test_cluster().node_scope(place),
            definition: definition.to_string(),
            port: if step == "sent" {
                "Billing".to_string()
            } else {
                String::new()
            },
            ..InstanceHop::default()
        }
    }

    #[test]
    fn a_path_shows_each_steps_node_and_says_each_step_in_words() {
        let hops = [
            hop("received", 0, "OrdersIn"),
            hop("work-processed", 1, "Order in parts"),
            hop("sent", 2, "BillingHttps"),
        ];
        let [received, processed, sent] = hops.each_ref().map(node_name);
        let path = InstancePath::of(&hops);
        assert_eq!(path.shown, format!("{received} › {processed} › {sent}"));
        assert_eq!(
            path.title,
            format!(
                "received at OrdersIn on {received} › work-processed by Order in parts on \
                 {processed} › sent by Billing through BillingHttps on {sent}"
            )
        );
    }

    #[test]
    fn a_path_with_no_step_shows_nothing_and_says_so() {
        let path = InstancePath::of(&[]);
        assert_eq!(path.shown, "");
        assert_eq!(path.title, NO_STEP);
    }
}
