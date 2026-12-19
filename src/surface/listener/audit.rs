//! Audit pages follow this surface's authenticated connection and cluster boundary.

use serde_json::Value;

use super::ListenerSurface;
use crate::Refusal;
use crate::surface::OperatorSurface;

impl ListenerSurface {
    /// Read this connection's cluster audit as the held caller, or the connection itself.
    ///
    /// # Errors
    /// No connected source, or the source's refusal.
    pub fn audit_as(&self, caller: u64, query: &[(String, String)]) -> Result<Value, Refusal> {
        self.node
            .as_ref()
            .ok_or_else(|| Refusal::Unavailable(self.source()))?
            .audit(caller, query)
            .map_err(Refusal::from)
    }
}
