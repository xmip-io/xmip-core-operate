//! The debugger through a node's operate listener, as this side or as a
//! caller this process holds.

use runtime::plane::{DebuggerAsk, Outcome};
use serde_json::Value;

use super::ListenerSurface;
use crate::Refusal;
use crate::surface::OperatorSurface;

impl ListenerSurface {
    /// `ask` of the debugger, as `asked` says it, asked as `caller` (0:
    /// this side).
    ///
    /// # Errors
    ///
    /// The node's refusal, or why it was not reached; [`Refusal::Uncertain`]
    /// where a breakpoint may have been set.
    pub fn debugger_as(
        &self,
        caller: u64,
        ask: DebuggerAsk,
        asked: &Value,
    ) -> Result<Value, Refusal> {
        let Some(remote) = &self.node else {
            return Err(Refusal::Unavailable(self.source()));
        };
        let (outcome, answer) = remote.debugger(caller, ask, asked).map_err(|why| {
            self.lost(why.clone());
            Refusal::Unavailable(why)
        })?;
        let said = || answer.as_str().unwrap_or_default().to_string();
        match outcome {
            Outcome::Taken => Ok(answer),
            Outcome::Denied => Err(Refusal::Auth(said())),
            Outcome::Failed => Err(Refusal::io_said(said())),
            Outcome::Uncertain => {
                self.lost(said());
                Err(Refusal::Uncertain(said()))
            }
            _ => Err(Refusal::Invalid(said())),
        }
    }
}
