//! How every surface heads an Instance (`runtime-model.md` section 22;
//! ADR-0066, amendment 2026-12-08): its kind, the name of the Definition it
//! runs, then its identifier — `Work Process Order in parts · 0198…` — and
//! the tooltip beside it, saying what each part is. The owner, 2026-12-08:
//! *They have to have more than a guid as header, more like Receive, Send
//! (location) and then guid*. Said here once: `xmip instances` asks it Rust
//! to Rust, and section 29's list carries it to every .NET surface as each
//! Instance's `heading` and `heading_title`.

use observe::{WorkProcessInstance, WorkProcessInstances};

/// What an Instance is a run of: Xmip's own Definitions an Instance is kept
/// for, so a closed set.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum InstanceKind {
    /// A run of a Work Process.
    WorkProcess,
}

impl InstanceKind {
    /// Its word: the heading's first part.
    #[must_use]
    pub const fn word(self) -> &'static str {
        match self {
            Self::WorkProcess => "Work Process",
        }
    }

    /// What an Instance of it is, as its tooltip says.
    const fn meaning(self) -> &'static str {
        match self {
            Self::WorkProcess => {
                "a run of a Work Process, which keeps its own values and waits for Messages \
                 of its key"
            }
        }
    }

    /// What an Instance of it is identified by.
    const fn identified(self) -> &'static str {
        match self {
            Self::WorkProcess => "the Journey of the Message that started it",
        }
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
    /// named `definition`.
    #[must_use]
    pub fn of(kind: InstanceKind, definition: &str, instance: &str) -> Self {
        let word = kind.word();
        Self {
            shown: format!("{word} {definition} · {instance}"),
            title: format!(
                "{word}: what it is, {} · {definition}: the {word} it runs, by its \
                 configured name · {instance}: its identifier, {}",
                kind.meaning(),
                kind.identified()
            ),
        }
    }

    /// The heading of `one`, an Instance of the Work Process `list` lists.
    #[must_use]
    pub fn work_process(list: &WorkProcessInstances, one: &WorkProcessInstance) -> Self {
        Self::of(InstanceKind::WorkProcess, &list.work_process, &one.instance)
    }
}

#[cfg(test)]
mod tests {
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
        let heading = InstanceHeading::work_process(&list, &one);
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
}
