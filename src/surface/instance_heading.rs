//! How every surface heads an Instance (`runtime-model.md` section 22;
//! ADR-0066, amendment 2026-12-08): its kind, the name of the Definition it
//! runs, then its identifier — `Work Process Order in parts · 0198…` — and
//! the tooltip beside it, saying what each part is. The owner, 2026-12-08:
//! *They have to have more than a guid as header, more like Receive, Send
//! (location) and then guid*. Said here once: `xmip instances` asks it Rust
//! to Rust, and section 29's list carries it to every .NET surface as each
//! Instance's `heading` and `heading_title`. A Receive Location's and a
//! Send Location's Instances are headed the same way (ADR-0066, amendment
//! 2026-12-09): `Receive Location OrdersIn · 0198…`, `Send Location
//! BillingHttps · 0198…`, the tooltip naming the Location's Send Port.

use observe::work_process_instance::InstanceKind;
use observe::{WorkProcessInstance, WorkProcessInstances};

/// What a kind is called where a person reads it: the heading's first
/// part.
#[must_use]
pub const fn kind_name(kind: InstanceKind) -> &'static str {
    match kind {
        InstanceKind::WorkProcess => "Work Process",
        InstanceKind::ReceiveLocation => "Receive Location",
        InstanceKind::SendLocation => "Send Location",
    }
}

/// What an Instance of `kind` is, as its tooltip says.
const fn meaning(kind: InstanceKind) -> &'static str {
    match kind {
        InstanceKind::WorkProcess => {
            "a run of a Work Process, which keeps its own values and waits for Messages of its key"
        }
        InstanceKind::ReceiveLocation => "a Message the Receive Location received and published",
        InstanceKind::SendLocation => {
            "a Message the Send Location sent or tried for its Send Port, on its Journey: the \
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

/// An Instance as a surface heads it, and the tooltip beside the heading: a
/// text surface, which has none, writes the tooltip's words beside it.
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct InstanceHeading {
    /// Its kind, its Definition's name, then its identifier.
    pub shown: String,
    /// What each part is, joined by ` · `.
    pub title: String,
}

impl InstanceHeading {
    /// The heading of the Instance `instance` of the Definition of `kind`
    /// named `definition`; `port`, where not empty, the Send Port a Send
    /// Location sent it for, which the tooltip names.
    #[must_use]
    pub fn of(kind: InstanceKind, (definition, port): (&str, &str), instance: &str) -> Self {
        let word = kind_name(kind);
        let of_port = if port.is_empty() {
            String::new()
        } else {
            format!(", for the Send Port {port}")
        };
        Self {
            shown: format!("{word} {definition} · {instance}"),
            title: format!(
                "{word}: what it is, {} · {definition}: the {word} it runs, by its \
                 configured name{of_port} · {instance}: its identifier, {}",
                meaning(kind),
                identified(kind)
            ),
        }
    }

    /// The heading of `one`, an Instance of the Definition `list` lists: a
    /// Send Location's names the Send Port its path's send was for.
    #[must_use]
    pub fn listed(list: &WorkProcessInstances, one: &WorkProcessInstance) -> Self {
        let port = one
            .path
            .iter()
            .find(|hop| hop.step == "sent" && hop.definition == list.work_process)
            .map_or("", |hop| hop.port.as_str());
        Self::of(list.kind, (&list.work_process, port), &one.instance)
    }
}

#[cfg(test)]
mod tests {
    use observe::work_process_instance::InstanceHop;

    use super::*;

    #[test]
    fn an_instance_is_headed_by_its_kind_its_definition_and_its_identifier() {
        let list = WorkProcessInstances {
            work_process: "Order in parts".to_string(),
            ..WorkProcessInstances::default()
        };
        let one = WorkProcessInstance {
            instance: "0198-a".to_string(),
            ..WorkProcessInstance::default()
        };
        let heading = InstanceHeading::listed(&list, &one);
        assert_eq!(heading.shown, "Work Process Order in parts · 0198-a");
        let parts: Vec<&str> = heading.title.split(" · ").collect();
        assert_eq!(parts.len(), 3, "one part said for each: {}", heading.title);
        assert!(parts[0].starts_with("Work Process: "), "{}", parts[0]);
        assert!(
            parts[1].starts_with("Order in parts: the Work Process it runs"),
            "{}",
            parts[1]
        );
        assert!(
            parts[2].starts_with("0198-a: its identifier, the Journey"),
            "{}",
            parts[2]
        );
    }

    #[test]
    fn a_receive_locations_and_a_send_locations_instances_are_headed_by_their_kind() {
        let one = WorkProcessInstance {
            instance: "0198-b".to_string(),
            path: vec![InstanceHop {
                step: "sent".to_string(),
                definition: "BillingHttps".to_string(),
                port: "Billing".to_string(),
                ..InstanceHop::default()
            }],
            ..WorkProcessInstance::default()
        };
        for (kind, name, shown, by) in [
            (
                InstanceKind::ReceiveLocation,
                "OrdersIn",
                "Receive Location OrdersIn · 0198-b",
                "the Message received",
            ),
            (
                InstanceKind::SendLocation,
                "BillingHttps",
                "Send Location BillingHttps · 0198-b",
                "the Journey it was sent on",
            ),
        ] {
            let list = WorkProcessInstances {
                kind,
                work_process: name.to_string(),
                ..WorkProcessInstances::default()
            };
            let heading = InstanceHeading::listed(&list, &one);
            assert_eq!(heading.shown, shown);
            assert_eq!(heading.title.split(" · ").count(), 3, "{}", heading.title);
            assert!(heading.title.ends_with(by), "{}", heading.title);
            assert_eq!(
                heading.title.contains("for the Send Port Billing"),
                kind == InstanceKind::SendLocation,
                "a Send Location's tooltip names its Send Port: {}",
                heading.title
            );
        }
    }
}
