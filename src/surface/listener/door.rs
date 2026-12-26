//! The acts asked at a node's door through its operate listener, as this
//! side or as a caller this process holds, each written to Xmip Storage
//! and taken by the node that owns what it acts on (ADR-0014, amendments
//! 2026-11-13 and 2026-12-09): what came of it, taken, asked, refused or uncertain.
//! Every act is its type's action, by its typed identifier (ADR-0052,
//! amendment 2026-12-09); a pause or resume of a scope is the Pause or
//! Resume of what takes work there, as what it is.

use action::ActionId;
use runtime::plane::remote::Outcome;

use super::ListenerSurface;
use crate::surface::acted::{Acted, ScopeAction, ScopeOperation};
use crate::surface::{Asked, OperatorSurface};

impl ListenerSurface {
    /// `action` on each of `objects`, as the caller this process holds by
    /// `caller` (`runtime::plane::held`), 0 for this side itself: what came
    /// of each, in their order. The listener's node is the door; each node
    /// that owns objects is asked once, carrying every object of its own
    /// (ADR-0052, amendment 2026-12-09). A node that was not reached is
    /// lost, and its objects refused in the surface's words; one lost after
    /// it was asked leaves its objects uncertain.
    pub fn act_as(&self, caller: u64, action: ActionId, objects: &[Asked]) -> Vec<Acted> {
        let mut acted = vec![Acted::declined(self.source()); objects.len()];
        let Some(node) = &self.node else {
            return acted;
        };
        for (at, places) in crate::surface::by_node(objects) {
            let asked: Vec<(&str, &str)> = places
                .iter()
                .map(|&place| {
                    (
                        objects[place].target.as_str(),
                        objects[place].expected.as_str(),
                    )
                })
                .collect();
            match node.act(caller, at, action, &asked) {
                Ok(answers) => {
                    for (place, (outcome, said)) in places.into_iter().zip(answers) {
                        if outcome == Outcome::Uncertain {
                            self.lost(said.clone());
                        }
                        acted[place] = Acted::of(outcome, said);
                    }
                }
                Err(said) => {
                    self.lost(said);
                    for place in places {
                        acted[place] = Acted::declined(self.source());
                    }
                }
            }
        }
        acted
    }

    /// Pause or resume `scope`, asked as `caller` (0: this side) at the
    /// door of the node it is on with the action of what takes work there —
    /// the node, a stage, a Receive Location, a Work Process or a Send Port
    /// ([`ScopeAction::on`]; ADR-0014, amendment 2026-12-09): taken, asked,
    /// refused or uncertain, and the sentence. A scope on no node, or one where
    /// nothing takes work, is refused before any node is asked.
    pub fn control_as(&self, caller: u64, scope: &str, action: ScopeAction) -> ScopeOperation {
        let node = crate::surface::scope_tree::node_scope(scope);
        let acted = match action.on(scope) {
            _ if node.is_empty() => Acted::declined(format!(
                "{scope} is on no node: pause each node beneath it, \
                 xmip:///<cluster>/node/<name>, or a scope beneath one"
            )),
            None => Acted::declined(format!(
                "nothing at {scope} takes work: the node, a stage where it begins, \
                 <node>/SendPort, or a Receive Location, Work Process or Send Port it runs \
                 is paused"
            )),
            Some(id) => {
                let asked = Asked {
                    node,
                    target: scope.to_string(),
                    expected: String::new(),
                };
                self.act_as(caller, id, std::slice::from_ref(&asked))
                    .pop()
                    .unwrap_or_else(|| Acted::declined(self.source()))
            }
        };
        ScopeOperation::of(scope, action, &acted)
    }
}
