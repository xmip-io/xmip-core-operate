//! `xmip_operate.h` section 11: Events, subscribed, forwarded.
//!
//! A program in any language that loaded this library subscribes to the
//! process's hub, `xmip-core-cluster`'s `delivery::hub::Hub::process`, and
//! these files do nothing else: the matching rule is the event crate's,
//! and the authorization gate, the queue and the audit are the cluster's
//! delivery (ADR-0065, ADR-0052). The header's
//! action and outcome integers cross in `crossing`, converted by
//! `crate::wire` with every other enum that crosses the header.
//!
//! The hub's exports (`hub`), what crosses (`crossing`) and the gate
//! (`gate`) are the node's. What a read publication carries of Event
//! subscriptions and who is not heard (`subscription`, `unheard`) a remote
//! build carries too.

#[cfg(feature = "node")]
mod crossing;
#[cfg(feature = "node")]
mod gate;
#[cfg(feature = "node")]
mod hub;
mod subscription;
mod unheard;

#[cfg(feature = "node")]
pub use gate::xmip_event_authorize_v1;
#[cfg(feature = "node")]
pub use hub::{
    xmip_event_batch_free_v1, xmip_event_listen_v1, xmip_event_next_v1, xmip_event_publish_v1,
    xmip_event_subscribe_v1, xmip_event_unsubscribe_v1,
};
pub use subscription::xmip_publication_event_subscriptions_v1;
#[cfg(feature = "node")]
pub use subscription::{xmip_event_subscription_act_v1, xmip_event_subscriptions_v1};
#[cfg(feature = "node")]
pub use unheard::{xmip_event_batch_unheard_v1, xmip_event_unheard_v1};
