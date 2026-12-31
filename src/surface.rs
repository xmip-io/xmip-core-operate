//! What every screen, command and cmdlet reads, implemented once in Rust
//! (ADR-0052 clause 1; ADR-0014, amendment 2026-11-17): the
//! [`OperatorSurface`] a surface answers through, over a published snapshot
//! (`snapshot`) or a node's operate listener, on this machine or another
//! (`listener`), chosen by what the line and the host's document state
//! (`choice`); the scope tree a publication is (`scope_index`), its rows
//! (`scope_item`), what an argument selects (`scope_selection`), the six
//! figures (`figures`) and the pressure on what a node bounds beside them
//! (`pressure_figures`), and how each is said to a person (`english`).
//!
//! The rules beneath are the crates': a scope's segments and the wildcard
//! are `node`'s, a mood, its rollup and the worst-first order `observe`'s,
//! a publication's reading `observe::Publication`'s and a node reached at
//! its listener `runtime::plane::Remote`'s.

pub mod acted;
pub mod choice;
pub mod cluster_named;
pub mod configuration_verdict;
pub mod dead_message_query;
pub mod english;
pub mod event_subscription_query;
pub mod failed_message_list;
pub mod figures;
pub mod instance_path;
pub mod instance_query;
pub mod instance_uri;
pub mod list_order;
pub mod listener;
pub mod node_capability;
pub mod pressure_figures;
pub mod process_monitor;
pub mod publication_reading;
pub mod run_header;
pub mod scope_index;
pub mod scope_item;
pub mod scope_selection;
pub mod scope_tree;
pub mod snapshot;
mod snapshot_watch;
pub mod subscription_query;
pub mod throughput;

use std::collections::HashMap;
use std::sync::Arc;
use std::time::Duration;

use action::ActionId;
use observe::topology::from_to::FromTo;
use observe::{Count, Counted, EventSubscription, HealthRecord, Naming, XmipDeadMessage};
use observe::{Subscription, Unheard, WorkProcessInstances};
use xcore::wake::Revision;

use crate::Refusal;
use acted::{Acted, ScopeAction, ScopeOperation, SecretOperation, SecretRecord};
use failed_message_list::XmipFailedMessageList;
use figures::Figures;
use node_capability::NodeCapability;
use pressure_figures::PressureFigures;
use run_header::RunHeader;
use runtime::plane::DebuggerAsk;
use scope_index::ScopeIndex;
use scope_item::ScopeItem;
use scope_tree::ROOT;

/// That a surface's publication may have advanced: its revision, and its
/// source when it was told.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct SurfaceChange {
    pub revision: u64,
    pub source: String,
}

/// How long a watch with nothing to look at rests before it rests again.
/// The raise of its stop wakes it at once, so no end waits on this.
const REST: Duration = Duration::from_secs(3600);

/// Whether a watch's stop is raised. A stop is a [`Revision`] raised once,
/// from any thread, which wakes every wait on it at once: a watch never
/// looks at it again and again.
#[must_use]
pub fn stopped(stop: &Revision) -> bool {
    stop.now() > 0
}

/// Rest until `stop` is raised.
fn rest_until(stop: &Revision) {
    while stop.wait(0, REST) == 0 {}
}

/// What a surface reads and the two acts on a scope it takes. Every other
/// answer is composed of these where the surface has nothing better; a
/// surface over a publication answers each from its reading.
pub trait OperatorSurface {
    /// Where its answers come from, in words: `SNAPSHOT — <path>`,
    /// `REMOTE — <address>`, or why it reaches nothing.
    fn source(&self) -> String;

    /// The records at and beneath `scope`, worst first.
    fn health(&self, scope: &str) -> Vec<HealthRecord>;

    /// One figure at `scope`.
    fn measure(&self, scope: &str, counted: Counted) -> Option<Count>;

    /// Pause everything at and beneath `scope`, as `who`: the sentence.
    fn pause_scope(&self, scope: &str, who: &str) -> String;

    /// Resume everything at and beneath `scope`: the sentence.
    fn resume_scope(&self, scope: &str) -> String;

    /// The six figures at `scope`.
    fn figures(&self, scope: &str) -> Figures {
        Figures::read(self, scope)
    }

    /// The pressure on what a node bounds at `scope` (ADR-0076 clause 1).
    fn pressure(&self, scope: &str) -> PressureFigures {
        PressureFigures::read(self, scope)
    }

    /// Where a drill starts: the cluster the surface publishes at.
    fn root(&self) -> String {
        ROOT.to_string()
    }

    /// The whole publication as the scope tree it is.
    fn index(&self) -> Arc<ScopeIndex> {
        Arc::new(ScopeIndex::build(self.health(ROOT), &[], 0, &self.source()))
    }

    /// `scope`'s row.
    fn describe(&self, scope: &str) -> ScopeItem {
        ScopeItem::read(self, scope)
    }

    /// The rows directly beneath `scope`, worst first.
    fn children(&self, scope: &str) -> Vec<ScopeItem> {
        ScopeItem::children(self, scope)
    }

    /// Each thing the publication draws, by its scope, with where its work
    /// came from and went (`observe::topology::from_to`).
    fn paths(&self) -> Arc<HashMap<String, FromTo>> {
        Arc::default()
    }

    /// Where the work observed at `scope` came from and went, its two ends:
    /// its own where the publication draws it, else the nearest thing above
    /// it that the publication draws, where what is beneath that carries its
    /// traffic (`FromTo::beneath`) — a leaf of a Receive Location has its
    /// Location's, a node's capability none (ADR-0052, amendment
    /// 2026-12-09).
    fn ends(&self, scope: &str) -> FromTo {
        let paths = self.paths();

        if paths.is_empty() {
            return FromTo::default();
        }

        let own = scope_tree::join(&scope_tree::parts(scope));
        let mut at = own.clone();

        loop {
            if let Some(said) = paths.get(&at) {
                return if at == own || said.beneath {
                    said.clone()
                } else {
                    FromTo::default()
                };
            }
            if at == ROOT {
                return FromTo::default();
            }
            at = scope_tree::parent(&at);
        }
    }

    /// What the run was started with, where the publisher says.
    fn run(&self) -> RunHeader {
        RunHeader::default()
    }

    /// How the cluster is named for a person, where the publisher says: the
    /// short name its file declares and the file (`cluster_named`).
    fn naming(&self) -> Naming {
        Naming::default()
    }

    /// What `node` declares: what it published, else what the run started
    /// it with.
    fn capability(&self, node: &str) -> NodeCapability {
        let published = self.index().capability(node);

        if published.said() {
            published
        } else {
            self.run().capability(node)
        }
    }

    /// Tell `each` that the publication may have advanced — first at once,
    /// then each time it does — until `stop` is raised, which ends the watch
    /// at once ([`stopped`]). Shared, so what tells the watch from another
    /// thread wakes the same wait.
    fn watch(&self, stop: &Arc<Revision>, each: &mut dyn FnMut(&SurfaceChange)) {
        each(&SurfaceChange {
            revision: 0,
            source: self.source(),
        });
        rest_until(stop);
    }

    /// The Subscriptions the nodes route by.
    fn subscriptions(&self) -> Vec<Subscription> {
        Vec::new()
    }

    /// The Event subscriptions the nodes hold, and the members they do not
    /// hear.
    fn event_subscriptions(&self) -> (Vec<EventSubscription>, Vec<Unheard>) {
        (Vec::new(), Vec::new())
    }

    /// What the nodes' Dead Message Queues keep.
    fn dead_messages(&self) -> Vec<XmipDeadMessage> {
        Vec::new()
    }

    /// The Instances of each Work Process the nodes run, and the Messages
    /// that failed in its queue (`runtime-model.md` section 22; open problem
    /// 192).
    fn work_process_instances(&self) -> Vec<WorkProcessInstances> {
        Vec::new()
    }

    /// The Messages that failed at or beneath `scope`, each Port's page
    /// from `from`, at most `most` of each (0: a hundred).
    fn failed_messages(&self, _scope: &str, _from: u64, _most: u32) -> XmipFailedMessageList {
        XmipFailedMessageList::unlisted()
    }

    /// `action` on each of `objects` — each where it is, what it is called
    /// there and the state its asker found it in — as `who`: what came of
    /// each, in their order (ADR-0052, amendment 2026-12-09). A surface that
    /// reaches nodes asks each once, carrying every object of its own.
    fn act(&self, action: ActionId, objects: &[Asked], who: &str) -> Vec<Acted>;

    /// Why this surface declines every act asked of it, in its own words —
    /// a snapshot's, which is never acted on — or `None` where an act is
    /// asked at a node's door, which still decides. What a surface reads to
    /// offer no act it would only decline: never its kind or its name.
    fn declines(&self) -> Option<String> {
        None
    }

    /// Pause or resume `scope`, as `who`.
    fn control(&self, scope: &str, action: ScopeAction, who: &str) -> ScopeOperation {
        let result = match action {
            ScopeAction::Pause => self.pause_scope(scope, who),
            ScopeAction::Resume => self.resume_scope(scope),
        };

        ScopeOperation {
            scope: scope.to_string(),
            action,
            applied: true,
            outcome: acted::ActOutcome::Taken,
            result,
        }
    }

    /// `ask` of the debugger, as `asked` says it in the JSON `xmip_operate.h`
    /// section 33 says.
    ///
    /// # Errors
    ///
    /// The node's refusal, or why no node was asked.
    fn debugger(
        &self,
        _ask: DebuggerAsk,
        _asked: &serde_json::Value,
    ) -> Result<serde_json::Value, Refusal> {
        Err(Refusal::Unsupported(format!(
            "{} reaches no node, so has no debugger",
            self.source()
        )))
    }

    /// The secrets the node at `node` keeps, never a value.
    ///
    /// # Errors
    ///
    /// Why they were not listed.
    fn secrets(&self, _node: &str) -> Result<Vec<SecretRecord>, Refusal> {
        Err(Refusal::Unsupported(format!(
            "{} reaches no node, so lists no secrets",
            self.source()
        )))
    }

    /// Set the secret `name` of `kind` on the node at `node`, as `who`.
    fn set_secret(
        &self,
        node: &str,
        name: &str,
        (_kind, _value): (&str, &str),
        _who: &str,
    ) -> SecretOperation {
        let why = format!("{} reaches no node to set a secret", self.source());
        SecretOperation::of(node, name, &Acted::declined(why))
    }
}

/// One object an act is asked on: the node that owns it, what it is called
/// there, and the state its asker found it in, empty for none — what the
/// node checks before it acts, refusing where it is no longer so.
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct Asked {
    pub node: String,
    pub target: String,
    pub expected: String,
}

/// An act as every surface's caller asks one (`xmip_operate.h` section 30):
/// `{"action","objects":[{"node","target","expected"}]}`, read.
///
/// # Errors
///
/// Why it does not read: not JSON, or no action Xmip declares.
pub fn asked(input: &str) -> Result<(ActionId, Vec<Asked>), Refusal> {
    let asked: serde_json::Value =
        serde_json::from_str(input).map_err(|error| Refusal::Malformed(error.to_string()))?;
    let action = asked["action"]
        .as_u64()
        .and_then(|wire| u32::try_from(wire).ok())
        .map(ActionId::from_wire)
        .filter(|action| action.declared().is_some())
        .ok_or_else(|| Refusal::Invalid("REFUSED: no action Xmip declares".to_string()))?;
    let objects = asked["objects"].as_array().map_or(&[][..], Vec::as_slice);
    let text =
        |one: &serde_json::Value, key: &str| one[key].as_str().unwrap_or_default().to_string();
    Ok((
        action,
        objects
            .iter()
            .map(|one| Asked {
                node: text(one, "node"),
                target: text(one, "target"),
                expected: text(one, "expected"),
            })
            .collect(),
    ))
}

/// Each node `objects` are at, in the order first named, with the places of
/// its objects among them: what a surface asks each node once with.
#[must_use]
pub fn by_node(objects: &[Asked]) -> Vec<(&str, Vec<usize>)> {
    let mut nodes: Vec<(&str, Vec<usize>)> = Vec::new();
    for (place, one) in objects.iter().enumerate() {
        match nodes.iter_mut().find(|(at, _)| *at == one.node) {
            Some((_, places)) => places.push(place),
            None => nodes.push((one.node.as_str(), vec![place])),
        }
    }
    nodes
}

/// A value a line or a document gives, none where it is blank.
pub(crate) fn given(value: Option<&str>) -> Option<&str> {
    value.filter(|value| !value.trim().is_empty())
}
