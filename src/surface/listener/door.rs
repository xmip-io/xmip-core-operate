//! The acts asked at a node's door through its operate listener, as this
//! side or as a caller this process holds, each written to Xmip Storage
//! and taken by the node that owns what it acts on (ADR-0014, amendments
//! 2026-11-13 and 2026-12-09): what came of it, taken, asked or refused.

use observe::{Act, Noun};

use super::ListenerSurface;
use crate::surface::OperatorSurface;
use crate::surface::acted::{ActOutcome, Acted, ScopeAction, ScopeOperation};

impl ListenerSurface {
    /// `act` on the `noun` called `target` of the node at `at`, as the
    /// caller this process holds by `caller` (`runtime::plane::held`), 0
    /// for this side itself: what came of it. A node that did not answer is
    /// lost, and the act refused in the surface's words.
    pub fn act_as(&self, caller: u64, at: &str, noun: Noun, target: &str, act: Act) -> Acted {
        let Some(node) = &self.node else {
            return Acted::declined(self.source());
        };

        match node.act(caller, at, (noun.word(), target, act.word())) {
            Ok((outcome, said)) => Acted {
                outcome: ActOutcome::of(outcome),
                said,
            },
            Err(said) => {
                self.lost(said);
                Acted::declined(self.source())
            }
        }
    }

    /// `act` on the failed Message of `journey` at `scope`, asked of its
    /// node as `caller` (0: this side): the node and what came of it.
    pub fn act_message_as(
        &self,
        caller: u64,
        scope: &str,
        journey: &str,
        act: Act,
    ) -> (String, Acted) {
        crate::surface::failed_message_list::asked_on_node(scope, journey, act, |node| {
            self.act_as(caller, node, Noun::Message, journey, act)
        })
    }

    /// Pause or resume `scope`, asked as `caller` (0: this side) at the
    /// door of the node it is on, as a Subscription's pause is (ADR-0014,
    /// amendment 2026-12-09): taken, asked or refused, and the sentence; a
    /// scope on no node refused before any node is asked.
    pub fn control_as(&self, caller: u64, scope: &str, action: ScopeAction) -> ScopeOperation {
        let node = crate::surface::scope_tree::node_scope(scope);
        let acted = if node.is_empty() {
            Acted::declined(format!(
                "{scope} is on no node: pause each node beneath it, \
                 xmip:///<cluster>/node/<name>, or a scope beneath one"
            ))
        } else {
            self.act_as(caller, &node, Noun::Scope, scope, action.act())
        };
        ScopeOperation::of(scope, action, &acted)
    }
}
