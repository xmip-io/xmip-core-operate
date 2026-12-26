//! The secrets a node keeps, listed and set through its operate listener,
//! never a value read back (ADR-0019, amendment 2026-10-29), as this side
//! or as a caller this process holds.

use runtime::plane::remote::Outcome;

use super::ListenerSurface;
use crate::Refusal;
use crate::surface::OperatorSurface;
use crate::surface::acted::{Acted, SecretOperation, SecretRecord};

impl ListenerSurface {
    /// The secrets the node at `node` keeps, asked as `caller` (0: this
    /// side).
    ///
    /// # Errors
    ///
    /// Why they were not listed: the surface's source where no node is
    /// reached, else the node's words.
    pub fn secrets_as(&self, caller: u64, node: &str) -> Result<Vec<SecretRecord>, Refusal> {
        let Some(remote) = &self.node else {
            return Err(Refusal::Unavailable(self.source()));
        };

        remote
            .secrets(caller, node)
            .map(|listed| SecretRecord::listed(&listed))
            .map_err(Refusal::from)
    }

    /// Set the secret `name` of `kind` to `value` on the node at `node`,
    /// asked as `caller` (0: this side). A node that did not answer is
    /// lost, and the setting uncertain where it had been asked.
    pub fn set_secret_as(
        &self,
        caller: u64,
        node: &str,
        name: &str,
        (kind, value): (&str, &str),
    ) -> SecretOperation {
        let acted = match &self.node {
            None => Acted::declined(self.source()),
            Some(remote) => match remote.set_secret(caller, node, (name, kind, value)) {
                Ok((outcome, said)) => {
                    if outcome == Outcome::Uncertain {
                        self.lost(said.clone());
                    }
                    Acted::of(outcome, said)
                }
                Err(said) => {
                    self.lost(said.clone());
                    Acted::declined(said)
                }
            },
        };
        SecretOperation::of(node, name, &acted)
    }
}
