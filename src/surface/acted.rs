//! What came of an operator's act, said once for every surface: taken by
//! the node it is asked of, asked — written to Xmip Storage and not taken
//! yet within the door's bound, its node taking it as soon as it runs —
//! refused (ADR-0014, amendment 2026-11-13), or uncertain — sent, and the
//! node lost before it answered, or the library panicked in the middle of
//! it, so it may have been done; what came of a pause or a resume of a
//! scope; and what came of setting a secret.

use action::{Act, ActionId};
use runtime::plane::remote::Outcome;

use super::english;

/// What came of an act.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum ActOutcome {
    Taken,
    Asked,
    Refused,
    /// It may have been done: the object is checked before it is repeated.
    Uncertain,
}

impl ActOutcome {
    /// The outcome of what a node's door answered: taken, asked,
    /// uncertain, and refused for every other.
    #[must_use]
    pub const fn of(outcome: Outcome) -> Self {
        match outcome {
            Outcome::Taken => Self::Taken,
            Outcome::Asked => Self::Asked,
            Outcome::Uncertain => Self::Uncertain,
            _ => Self::Refused,
        }
    }

    /// The outcome of the status an act's export answered with
    /// (`xmip_remote_act_v1`, per object): `XMIP_OK` taken,
    /// `XMIP_E_AGAIN` asked, `XMIP_E_TRUNCATED` uncertain, and
    /// `XMIP_E_PANIC` too, for a panic says nothing of how far the act came;
    /// refused for every other.
    #[must_use]
    pub const fn of_status(code: i32) -> Self {
        match code {
            abi::ffi::status::OK => Self::Taken,
            abi::ffi::status::AGAIN => Self::Asked,
            abi::ffi::status::TRUNCATED | abi::ffi::status::PANIC => Self::Uncertain,
            _ => Self::Refused,
        }
    }

    /// Its word, lower case: `taken`, `asked`, `refused`, `uncertain`.
    #[must_use]
    pub const fn word(self) -> &'static str {
        match self {
            Self::Taken => "taken",
            Self::Asked => "asked",
            Self::Refused => "refused",
            Self::Uncertain => "uncertain",
        }
    }

    /// The sentence a person reads: `OK.`, `ASKED.`, `REFUSED:` or
    /// `UNCERTAIN:`, then `result` — said once where the node's own sentence
    /// opens with the word already, as a node's refusal does.
    #[must_use]
    pub fn said(self, result: &str) -> String {
        match self {
            Self::Taken => format!("OK. {result}"),
            Self::Asked => format!("ASKED. {result}"),
            Self::Refused => {
                let own = ["REFUSED: ", "REFUSED. "]
                    .iter()
                    .find_map(|word| result.strip_prefix(word));
                format!("REFUSED: {}", own.unwrap_or(result))
            }
            Self::Uncertain => {
                let own = result.strip_prefix("UNCERTAIN: ");
                format!("UNCERTAIN: {}", own.unwrap_or(result))
            }
        }
    }
}

/// An act on one of a node's nouns and what came of it.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct Acted {
    pub outcome: ActOutcome,
    /// The node's sentence, or why it was not asked.
    pub said: String,
}

impl Acted {
    /// What a node's door answered for one object: its outcome, and `said`
    /// as it stands — or, uncertain, what the operator does about it too.
    #[must_use]
    pub fn of(outcome: Outcome, said: String) -> Self {
        let outcome = ActOutcome::of(outcome);
        let said = match outcome {
            ActOutcome::Uncertain => format!("{said}. {}", english::UNCERTAIN_ACT),
            _ => said,
        };
        Self { outcome, said }
    }

    /// Not asked of any node, for `why`.
    #[must_use]
    pub fn declined(why: impl Into<String>) -> Self {
        Self {
            outcome: ActOutcome::Refused,
            said: why.into(),
        }
    }

    /// Whether the node took it.
    #[must_use]
    pub fn applied(&self) -> bool {
        self.outcome == ActOutcome::Taken
    }
}

/// The two acts an operator takes on a scope (ADR-0027 clause 5): there is
/// no start, stop or restart, because the thing that watches must not be
/// able to stop the thing it watches.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum ScopeAction {
    Pause,
    Resume,
}

impl ScopeAction {
    /// Its word, as a document writes it: `Pause`, `Resume`.
    #[must_use]
    pub const fn word(self) -> &'static str {
        match self {
            Self::Pause => "Pause",
            Self::Resume => "Resume",
        }
    }

    /// Its action on `scope`, as the type its place says that scope is
    /// (`observe::held`; ADR-0052, amendment 2026-12-09): a node's, a
    /// stage's, a Receive Location's, a Work Process's or a Send Port's own
    /// Pause or Resume, taken at its node's door as a Subscription's is;
    /// none for a scope that is none of them.
    #[must_use]
    pub fn on(self, scope: &str) -> Option<ActionId> {
        let act = match self {
            Self::Pause => Act::Pause,
            Self::Resume => Act::Resume,
        };
        observe::held(scope)?
            .actions
            .iter()
            .find(|action| action.act == Some(act))
            .map(|action| action.id)
    }
}

/// What came of a pause or a resume of a scope: taken by its node, asked of
/// it, refused or uncertain, and the sentence.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct ScopeOperation {
    pub scope: String,
    pub action: ScopeAction,
    /// Whether the node took it.
    pub applied: bool,
    pub outcome: ActOutcome,
    pub result: String,
}

impl ScopeOperation {
    /// `action` on `scope`, and what `acted` says came of it, the sentence
    /// opening with its outcome's word.
    #[must_use]
    pub fn of(scope: &str, action: ScopeAction, acted: &Acted) -> Self {
        Self {
            scope: scope.to_string(),
            action,
            applied: acted.applied(),
            outcome: acted.outcome,
            result: acted.outcome.said(&acted.said),
        }
    }
}

/// Who acts: `stated` trimmed, else `user`, the account the process runs
/// as.
#[must_use]
pub fn who(stated: Option<&str>, user: &str) -> String {
    match stated.map(str::trim) {
        Some(named) if !named.is_empty() => named.to_string(),
        _ => user.to_string(),
    }
}

/// A secret a node keeps, as a surface lists it: its name, its kind —
/// password, key or certificate — and when and by whom it was last set
/// (ADR-0019, amendment 2026-10-29). Never its value.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct SecretRecord {
    pub name: String,
    pub kind: String,
    /// When it was last set, Unix nanoseconds.
    pub set_unix_nanos: u64,
    pub set_by: String,
}

impl SecretRecord {
    /// The kinds a secret is.
    pub const KINDS: [&'static str; 3] = ["password", "key", "certificate"];

    /// The secrets a node's answer lists; none where it lists none.
    #[must_use]
    pub fn listed(answer: &serde_json::Value) -> Vec<Self> {
        let text = |secret: &serde_json::Value, name: &str| {
            secret[name].as_str().unwrap_or_default().to_string()
        };

        answer["secrets"].as_array().map_or_default(|secrets| {
            secrets
                .iter()
                .map(|secret| Self {
                    name: text(secret, "name"),
                    kind: text(secret, "kind"),
                    set_unix_nanos: secret["set_unix_nanos"].as_u64().unwrap_or(0),
                    set_by: text(secret, "set_by"),
                })
                .collect()
        })
    }
}

/// What came of setting a secret: whether it was set, the outcome, and the
/// sentence.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct SecretOperation {
    pub node: String,
    pub name: String,
    pub applied: bool,
    pub outcome: ActOutcome,
    pub result: String,
}

impl SecretOperation {
    /// Setting the secret `name` on the node at `node`, and what `acted`
    /// says came of it: a node's sentence as it stands, an uncertain one
    /// opening with its word.
    #[must_use]
    pub fn of(node: &str, name: &str, acted: &Acted) -> Self {
        Self {
            node: node.to_string(),
            name: name.to_string(),
            applied: acted.applied(),
            outcome: acted.outcome,
            result: match acted.outcome {
                ActOutcome::Uncertain => acted.outcome.said(&acted.said),
                _ => acted.said.clone(),
            },
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn an_act_that_may_have_been_done_is_never_said_refused() {
        let acted = Acted::of(Outcome::Uncertain, "the line dropped".to_string());

        assert_eq!(acted.outcome, ActOutcome::Uncertain);
        assert_eq!(acted.outcome.word(), "uncertain");
        assert!(!acted.applied());
        let said = acted.outcome.said(&acted.said);
        assert!(said.starts_with("UNCERTAIN: the line dropped. "), "{said}");
        assert!(said.ends_with("check the state of its object before repeating it."));
        assert_eq!(acted.outcome.said(&said), said, "said once");
        // A panic says nothing of how far the act came (open problem 709).
        for lost in [abi::ffi::status::TRUNCATED, abi::ffi::status::PANIC] {
            assert_eq!(ActOutcome::of_status(lost), ActOutcome::Uncertain);
        }
        assert_eq!(
            ActOutcome::of_status(abi::ffi::status::INTERNAL),
            ActOutcome::Refused
        );

        let scope = configure::fixture::test_cluster().node_scope(0);
        let paused = ScopeOperation::of(&scope, ScopeAction::Pause, &acted);
        assert_eq!(
            (paused.applied, paused.outcome),
            (false, ActOutcome::Uncertain)
        );
        assert_eq!(paused.result, said);
        let set = SecretOperation::of(&scope, "key", &acted);
        assert_eq!((set.applied, set.outcome), (false, ActOutcome::Uncertain));
        assert_eq!(set.result, said);
    }

    #[test]
    fn an_outcome_is_said_in_one_of_three_words() {
        assert_eq!(ActOutcome::of(Outcome::Taken).said("done"), "OK. done");
        assert_eq!(ActOutcome::of(Outcome::Asked).said("later"), "ASKED. later");
        assert_eq!(ActOutcome::of(Outcome::Denied).said("no"), "REFUSED: no");
        assert_eq!(
            ActOutcome::Refused.said("REFUSED: the node's own"),
            "REFUSED: the node's own",
            "said once"
        );
        assert_eq!(ActOutcome::Refused.word(), "refused");
        assert_eq!(who(Some(" ann "), "me"), "ann");
        assert_eq!(who(Some(" "), "me"), "me");
        assert_eq!(who(None, "me"), "me");
    }
}
