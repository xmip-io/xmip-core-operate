//! What a listener follows, told: the runtime's follow holds the node's
//! wait, and each time it tells, what it follows is taken from it, the
//! reading held goes and the watch is told at once — read by whoever asks
//! next, never before the telling. A lost node is told too, and the follow
//! tries it again on its own loop (ADR-0052, note of 2026-10-05), deciding
//! afresh what it follows as it reconnects.

use std::sync::Arc;
use std::sync::atomic::Ordering;
use std::time::Duration;

use runtime::plane::remote::Follows;
use xcore::lock::Locked;
use xcore::wake::Revision;

use super::ListenerSurface;
use crate::surface::{OperatorSurface, REST, SurfaceChange, rest_until};

impl ListenerSurface {
    /// Tell `each` what the surface is at now, then once each time the
    /// runtime's follow tells, until `stop` is raised or the surface ends
    /// ([`ListenerSurface::end`]): one wait, on the stop, which each telling
    /// wakes. Until 2026-12-28 it waited on the tellings a second at a time,
    /// so `xmip`'s Ctrl+C was heard up to a second late (open problem 342).
    pub(super) fn follow(&self, stop: &Arc<Revision>, each: &mut dyn FnMut(&SurfaceChange)) {
        each(&SurfaceChange {
            revision: 0,
            source: self.source(),
        });
        let Some(node) = &self.node else {
            rest_until(stop);
            return;
        };

        self.following.store(true, Ordering::Release);
        node.waking(stop);
        let mut seen = 0;

        while !node.ended() {
            let Ok(told) = node.follow(Follows::Answered, seen, Duration::ZERO) else {
                // Refused for good — the node is followed for another
                // publication — and asked again it answers the same: the
                // watch rests until its end rather than asking at once.
                rest_until(stop);
                break;
            };
            if told.told == seen {
                let moved = || node.ended() || node.state().told != seen;
                if stop.wait_unless(0, REST, moved) > 0 {
                    break;
                }
                continue;
            }
            seen = told.told;
            {
                let mut state = self.state.locked();
                state.follows = told.follows;
                state.told_revision = told.revision;
                state.held = None;
                if told.follows != Follows::Cluster {
                    state.gathered = String::new();
                }
                state.connected = told.reachable;
                state.reason = if told.reachable {
                    String::new()
                } else {
                    told.reason
                };
            }
            each(&SurfaceChange {
                revision: told.revision,
                source: self.source(),
            });
        }

        self.following.store(false, Ordering::Release);
    }

    /// End what follows the node, waking every wait on it at once.
    pub fn end(&self) {
        if let Some(node) = &self.node {
            node.end();
        }
    }
}

impl Drop for ListenerSurface {
    fn drop(&mut self) {
        self.end();
    }
}
