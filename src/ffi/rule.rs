//! `xmip_operate.h` section 7: the rules a surface calls instead of keeping
//! its own.
//!
//! The owner, 2026-09-24: *Code shall be uniquely placed, used by others,
//! who in turn have unique code used by others.* Scope containment, the
//! node and stage a scope is on and the one wildcard over scopes are
//! `node::Scope`'s and `node::wildcard`'s; a mood's word, its
//! color name, the rollup and the worst-first order are `observe::Health`'s
//! and `observe::Standing`'s; a
//! counted kind's word and the kind a stage counts are `observe::Counted`'s,
//! and what its figure means `observe::Figure`'s, those forwarded by
//! [`health`]; where a node's capability record sits is
//! `observe::capability`'s. The
//! stage words, their parse and the other facts of a stage, and a run's node
//! entry, are `node`'s, forwarded by [`node`]. The .NET surfaces cannot link
//! those crates, so this crate's cdylib — the one native library they
//! already load — forwards each: one call into the owner per export, the
//! pointers read and written, and no rule of its own (ADR-0027 and ADR-0052,
//! amendments 2026-09-24).
//!
//! Nothing here reads the snapshot or a table; every export is pure and may
//! be called from any thread, before any node started.
//!
//! In `ffi/`, the one folder of this crate that may hold unsafe code
//! (ADR-0050, amendment 2026-11-16).
#![expect(
    unsafe_code,
    reason = "a surface hands over the texts each rule reads and where to write its answer"
)]

pub mod health;
pub mod node;

use ::node::Scope;
use abi::ffi::{Str, status};

use crate::ffi::text::scope_text;

/// The header's fill shape, the crate's one: up to `cap` of `items` written
/// into `out`, their true count in `out_len`. Each entry is made as it is
/// written, its views borrowed from what the iterator walks, so nothing
/// holds entries pointing into itself. Where that is a handle's storage,
/// lent for as long as the handle lives rather than for the call, the
/// export casts `out` to the borrow it has: `*mut T` is invariant, so the
/// caller's lifetime and the handle's cannot meet otherwise.
///
/// # Safety
/// `out` is null or has room for `cap` entries; `out_len` is null or
/// writable.
pub(crate) unsafe fn fill<T>(
    items: impl IntoIterator<Item = T>,
    out: *mut T,
    cap: usize,
    out_len: *mut usize,
) {
    let mut count = 0usize;

    for item in items {
        if count < cap && !out.is_null() {
            // SAFETY: `count < cap` and `out` has room for `cap` entries.
            let slot = unsafe { out.add(count) };
            // SAFETY: `slot` is one of those entries, writable.
            unsafe { slot.write(item) };
        }
        count += 1;
    }

    if !out_len.is_null() {
        // SAFETY: `out_len` is writable per the contract, and not null.
        unsafe { *out_len = count };
    }
}

/// A refusal sentence written as UTF-8 into the caller's buffer, its true
/// length in `said_len` whether or not it fit — the way `xmip_validate_v1`
/// writes its report.
///
/// # Safety
/// `said` has room for `cap` bytes; `said_len` is writable.
pub(crate) unsafe fn refuse(sentence: &str, said: *mut u8, cap: usize, said_len: *mut usize) {
    // SAFETY: per the contract above.
    unsafe { hand(sentence.as_bytes(), said, cap, said_len) };
}

/// Bytes written into the caller's buffer, their true length in `out_len`
/// whether or not they fit: a sentence's, or DER (section 19). A null
/// `out_len` is told nothing, and a null `out` is given nothing.
///
/// # Safety
/// `out` is null or has room for `cap` bytes; `out_len` is null or
/// writable.
pub(crate) unsafe fn hand(bytes: &[u8], out: *mut u8, cap: usize, out_len: *mut usize) {
    if !out_len.is_null() {
        // SAFETY: `out_len` is writable per the contract, and not null.
        unsafe { *out_len = bytes.len() };
    }
    if cap > 0 && !out.is_null() {
        // SAFETY: `out` has room for `cap` bytes; at most `cap` are copied.
        unsafe { core::ptr::copy_nonoverlapping(bytes.as_ptr(), out, bytes.len().min(cap)) };
    }
}

/// `node::Scope::contains`, forwarded.
///
/// # Safety
/// Both scopes point at their stated length of readable bytes;
/// `out_contains` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_scope_contains_v1(
    scope: Str<'_>,
    candidate: Str<'_>,
    out_contains: *mut u8,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    abi::guarded(status::PANIC, || unsafe {
        scope_contains(scope, candidate, out_contains)
    })
}

/// [`xmip_scope_contains_v1`] within its guard.
unsafe fn scope_contains(scope: Str<'_>, candidate: Str<'_>, out_contains: *mut u8) -> i32 {
    // SAFETY: the caller upholds the header's contract on both.
    let (Some(scope), Some(candidate)) = (unsafe { scope_text(scope) }, unsafe {
        scope_text(candidate)
    }) else {
        return status::MALFORMED;
    };

    let contains = Scope::new(scope).contains(Scope::new(candidate));

    // SAFETY: `out_contains` is writable per the contract.
    unsafe { *out_contains = u8::from(contains) };
    status::OK
}

/// `node::wildcard::matches`, forwarded: the one wildcard, which every
/// surface's `ScopePattern` calls rather than keeping a copy (ADR-0052,
/// amendment 2026-09-19; moved to Rust 2026-09-29).
///
/// # Safety
/// Both strings point at their stated length of readable bytes;
/// `out_matches` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_scope_matches_v1(
    candidate: Str<'_>,
    pattern: Str<'_>,
    out_matches: *mut u8,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    abi::guarded(status::PANIC, || unsafe {
        scope_matches(candidate, pattern, out_matches)
    })
}

/// [`xmip_scope_matches_v1`] within its guard.
unsafe fn scope_matches(candidate: Str<'_>, pattern: Str<'_>, out_matches: *mut u8) -> i32 {
    // SAFETY: the caller upholds the header's contract on both.
    let (Some(candidate), Some(pattern)) = (unsafe { scope_text(candidate) }, unsafe {
        scope_text(pattern)
    }) else {
        return status::MALFORMED;
    };

    // SAFETY: `out_matches` is writable per the contract.
    unsafe { *out_matches = u8::from(::node::wildcard::matches(candidate, pattern)) };
    status::OK
}

/// `node::Scope::segments`, forwarded. Each entry borrows from `scope`.
///
/// # Safety
/// `scope` points at its stated length of readable bytes; `out` has room for
/// `cap` entries; `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_scope_parts_v1<'a>(
    scope: Str<'a>,
    out: *mut Str<'a>,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    abi::guarded(status::PANIC, || unsafe {
        scope_parts(scope, out, cap, out_len)
    })
}

/// [`xmip_scope_parts_v1`] within its guard.
unsafe fn scope_parts<'a>(
    scope: Str<'a>,
    out: *mut Str<'a>,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller upholds the header's contract on `scope`.
    let Some(scope) = (unsafe { scope_text(scope) }) else {
        return status::MALFORMED;
    };

    // SAFETY: per the contract above.
    unsafe {
        fill(
            Scope::new(scope).segments().map(Str::new),
            out,
            cap,
            out_len,
        );
    }
    status::OK
}

/// `node::Scope::node` and `node::Scope::stage`, forwarded: the node a
/// scope is on, borrowed from `scope`, and its stage's static word, each
/// empty where there is none.
///
/// # Safety
/// `scope` points at its stated length of readable bytes; `out_node` and
/// `out_stage` are writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_scope_node_v1<'a>(
    scope: Str<'a>,
    out_node: *mut Str<'a>,
    out_stage: *mut Str<'static>,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    abi::guarded(status::PANIC, || unsafe {
        scope_node(scope, out_node, out_stage)
    })
}

/// [`xmip_scope_node_v1`] within its guard.
unsafe fn scope_node<'a>(
    scope: Str<'a>,
    out_node: *mut Str<'a>,
    out_stage: *mut Str<'static>,
) -> i32 {
    // SAFETY: the caller upholds the header's contract on `scope`.
    let Some(scope) = (unsafe { scope_text(scope) }) else {
        return status::MALFORMED;
    };
    let scope = Scope::new(scope);

    // SAFETY: `out_node` is writable per the contract; what it is lent
    // borrows from the caller's `scope`.
    unsafe { out_node.write(scope.node().map_or(Str::empty(), Str::new)) };
    let stage = scope
        .stage()
        .map_or(Str::empty(), |stage| Str::new(stage.name()));
    // SAFETY: `out_stage` is writable per the contract; a stage's word is
    // static.
    unsafe { out_stage.write(stage) };
    status::OK
}

/// `observe::capability::declared`, forwarded: the node a capability record
/// sits beneath, and what its evidence declares — its roles and its Node
/// capabilities, these borrowed from `evidence` — or why it is refused.
///
/// # Safety
/// `scope` and `evidence` point at their stated length of readable bytes;
/// `roles` has room for `cap` entries, `capabilities` for
/// `capabilities_cap` and `refusal` for `refusal_cap` bytes; every other
/// out is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_capability_published_v1<'a, 'e>(
    scope: Str<'a>,
    evidence: Str<'e>,
    out_node: *mut Str<'a>,
    roles: *mut Str<'static>,
    cap: usize,
    out_len: *mut usize,
    capabilities: *mut Str<'e>,
    capabilities_cap: usize,
    capabilities_len: *mut usize,
    refusal: *mut u8,
    refusal_cap: usize,
    refusal_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    abi::guarded(status::PANIC, || unsafe {
        capability_published(
            scope,
            evidence,
            out_node,
            (roles, cap, out_len),
            (capabilities, capabilities_cap, capabilities_len),
            (refusal, refusal_cap, refusal_len),
        )
    })
}

/// [`xmip_capability_published_v1`] within its guard: each list as its
/// buffer, its room and where its length is written.
unsafe fn capability_published<'a, 'e>(
    scope: Str<'a>,
    evidence: Str<'e>,
    out_node: *mut Str<'a>,
    (roles, cap, out_len): (*mut Str<'static>, usize, *mut usize),
    (capabilities, capabilities_cap, capabilities_len): (*mut Str<'e>, usize, *mut usize),
    (refusal, refusal_cap, refusal_len): (*mut u8, usize, *mut usize),
) -> i32 {
    // SAFETY: the caller upholds the header's contract on both.
    let (Some(scope), Some(evidence)) = (unsafe { scope_text(scope) }, unsafe {
        scope_text(evidence)
    }) else {
        return status::MALFORMED;
    };
    let Some((node, said)) = observe::capability::declared(scope, evidence) else {
        return status::NOT_FOUND;
    };

    // SAFETY: `out_node` is writable per the contract; the node borrows
    // from the caller's `scope`.
    unsafe { out_node.write(Str::new(node)) };
    // SAFETY: the roles' and the refusal's buffers per the contract above.
    let declared = unsafe {
        node::write_declared(said, roles, cap, out_len, refusal, refusal_cap, refusal_len)
    };
    if declared == status::OK {
        let named = ::node::Capability::named_in(evidence);
        // SAFETY: the capabilities' buffer per the contract above; each
        // borrows from the caller's `evidence`.
        unsafe {
            fill(
                named.into_iter().map(Str::new),
                capabilities,
                capabilities_cap,
                capabilities_len,
            );
        }
    } else {
        // SAFETY: `capabilities_len` is writable per the contract.
        unsafe { *capabilities_len = 0 };
    }
    declared
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_null_length_or_buffer_is_written_nothing_and_never_dereferenced() {
        // SAFETY: both nulls are what the test hands over; nothing is written.
        unsafe { hand(b"said", core::ptr::null_mut(), 4, core::ptr::null_mut()) };
        let mut length = 0usize;
        // SAFETY: a null buffer, and a writable length.
        unsafe { hand(b"said", core::ptr::null_mut(), 4, &raw mut length) };
        assert_eq!(length, 4, "the true length, with nothing copied");
        // SAFETY: a null length and a null buffer of no room.
        unsafe {
            fill(
                [Str::new("a")],
                core::ptr::null_mut(),
                1,
                core::ptr::null_mut(),
            );
        }
    }

    use crate::ffi::text::lent as text;

    fn contains(scope: &str, candidate: &str) -> bool {
        let mut out = 9u8;
        // SAFETY: both borrow live strings; `out` is writable.
        let code =
            unsafe { xmip_scope_contains_v1(Str::new(scope), Str::new(candidate), &raw mut out) };

        assert_eq!(code, status::OK);
        out == 1
    }

    #[test]
    fn the_wildcard_crosses_as_the_one_rule() {
        let matches = |candidate: &str, pattern: &str| {
            let mut out = 9u8;
            // SAFETY: both borrow live strings; `out` is writable.
            let code = unsafe {
                xmip_scope_matches_v1(Str::new(candidate), Str::new(pattern), &raw mut out)
            };
            assert_eq!(code, status::OK);
            out == 1
        };

        let cluster = configure::fixture::test_cluster();
        let (node, initial) = (cluster.node_scope(0), &cluster.node(0).name[..1]);
        let pattern = format!("{}/node/{}*", cluster.name, initial.to_lowercase());
        assert!(matches(&node, &pattern));
        assert!(!matches(&node, &format!("{}/node", cluster.scope())));
        assert!(matches("", "*"));
    }

    fn parts(scope: &str) -> (i32, Vec<String>) {
        let mut out = [Str::empty(); 8];
        let mut len = 0usize;
        // SAFETY: `out` has 8 entries; `len` is writable.
        let code =
            unsafe { xmip_scope_parts_v1(Str::new(scope), out.as_mut_ptr(), 8, &raw mut len) };

        (
            code,
            out[..len.min(8)].iter().map(|part| text(*part)).collect(),
        )
    }

    #[test]
    fn every_export_has_the_shape_the_binding_declares() {
        use abi::operate::rule;

        // A signature that drifted from xmip-core-abi's fails to compile here.
        let _: rule::ScopeContainsFn = xmip_scope_contains_v1;
        let _: rule::ScopeMatchesFn = xmip_scope_matches_v1;
        let _: rule::ScopePartsFn = xmip_scope_parts_v1;
        let _: rule::ScopeNodeFn = xmip_scope_node_v1;
        let _: rule::CapabilityPublishedFn = xmip_capability_published_v1;
    }

    #[test]
    fn a_capability_record_crosses_as_observe_reads_it() {
        let evidence = ::node::Capability::of(&[::node::NodeRole::Sending])
            .with_declared(&[::node::ONLINE.to_string(), "erp-direct".to_string()])
            .expect("two Node capabilities should be declared")
            .evidence();
        let published = |scope: &str, evidence: &str| {
            let (mut node, mut roles) =
                (Str::empty(), [Str::empty(); ::node::NodeRole::WORDS.len()]);
            let mut named = [Str::empty(); 4];
            let (mut len, mut named_len, mut said_len) = (0usize, 9usize, 0usize);
            let mut said = [0u8; 256];
            // SAFETY: every buffer has the capacity passed; every out writable.
            let code = unsafe {
                xmip_capability_published_v1(
                    Str::new(scope),
                    Str::new(evidence),
                    &raw mut node,
                    roles.as_mut_ptr(),
                    7,
                    &raw mut len,
                    named.as_mut_ptr(),
                    named.len(),
                    &raw mut named_len,
                    said.as_mut_ptr(),
                    said.len(),
                    &raw mut said_len,
                )
            };
            let words: Vec<String> = roles[..len.min(::node::NodeRole::WORDS.len())]
                .iter()
                .map(|s| text(*s))
                .collect();
            let named: Vec<String> = named[..named_len.min(4)].iter().map(|s| text(*s)).collect();
            let sentence = String::from_utf8(said[..said_len.min(256)].to_vec())
                .expect("the refusal should be UTF-8");
            (code, text(node), words, named, sentence)
        };

        let cluster = configure::fixture::test_cluster();
        let sender = &cluster.with_role("sending").name;
        let at = format!("{}/{sender}", cluster.scope());
        let capability = format!("{at}/capability");

        let (code, node, words, named, said) = published(&capability, &evidence);
        assert_eq!((code, &node), (status::OK, sender));
        assert_eq!(named, ["online", "erp-direct"], "its Node capabilities");
        assert_eq!((words, said), (vec!["sending".to_string()], String::new()));

        let (code, node, _, named, said) = published(&capability, "declares relay;");
        assert_eq!((code, &node), (status::INVALID, sender));
        assert!(said.starts_with("REFUSED"), "{said}");
        assert_eq!(
            named,
            [] as [String; 0],
            "a refusal names no Node capability"
        );

        assert_eq!(
            published(&format!("{at}/ReceiveLocation"), &evidence).0,
            status::NOT_FOUND
        );
    }

    #[test]
    fn containment_is_node_scope_and_nothing_else() {
        let cluster = configure::fixture::test_cluster();
        let (name, scope) = (&cluster.name, cluster.scope());
        for (scope, candidate) in [
            (scope.clone(), format!("{scope}/ReceiveLocation/a")),
            (scope.clone(), format!("{scope}x")),
            (String::new(), scope.clone()),
            (
                format!("xmip://localhost/{name}"),
                format!("{scope}/ReceiveLocation"),
            ),
            (format!("XMIP:///{name}"), scope),
        ] {
            assert_eq!(
                contains(&scope, &candidate),
                Scope::new(&scope).contains(Scope::new(&candidate)),
                "{scope} / {candidate}"
            );
        }
    }

    #[test]
    fn the_parts_are_node_scope_segments_borrowed_from_the_input() {
        let node = configure::fixture::test_cluster().node(0).name.clone();
        let (code, read) = parts(&format!(
            "xmip://localhost:9000/{node}/ReceiveLocation/orders/"
        ));

        assert_eq!(code, status::OK);
        assert_eq!(read, [node.as_str(), "ReceiveLocation", "orders"]);
        assert_eq!(parts("xmip:///").1, [] as [String; 0]);
    }

    #[test]
    fn the_node_and_stage_are_node_scopes_and_the_cluster_is_none() {
        let node = |scope: &str| {
            let (mut node, mut stage) = (Str::empty(), Str::empty());
            // SAFETY: `scope` borrows a live string; both outs are writable.
            let code =
                unsafe { xmip_scope_node_v1(Str::new(scope), &raw mut node, &raw mut stage) };
            assert_eq!(code, status::OK);
            (text(node), text(stage))
        };

        let cluster = configure::fixture::test_cluster();
        let (at, first) = (cluster.scope(), cluster.node_scope(0));
        let received = format!("{first}/ReceivePort/tcp/ReceiveLocation/tcp");
        for scope in [
            received.clone(),
            format!("{}/Subscription/x", cluster.node_scope(1)),
            format!("{at}/round-trip/SendPort/tcp/json"),
            format!("{at}/node"),
            "xmip:///".to_string(),
        ] {
            let read = Scope::new(&scope);
            assert_eq!(
                node(&scope),
                (
                    read.node().unwrap_or_default().to_string(),
                    read.stage().map_or("", ::node::Stage::name).to_string()
                ),
                "{scope}"
            );
        }
        assert_eq!(
            node(&received),
            (cluster.node(0).name.clone(), "receive".to_string())
        );
        assert_eq!(node(&format!("{at}/x")), (String::new(), String::new()));
    }

    #[test]
    fn a_short_buffer_is_told_the_true_count() {
        let mut len = 0usize;
        let scope = format!("{}/b/c", configure::fixture::test_cluster().scope());
        // SAFETY: `cap` is 0, so `out` is never written.
        let code = unsafe {
            xmip_scope_parts_v1(Str::new(&scope), core::ptr::null_mut(), 0, &raw mut len)
        };

        assert_eq!(code, status::OK);
        assert_eq!(len, 3);
    }
}
