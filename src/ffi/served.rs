//! `xmip_operate.h` section 17, the node's side, for a program that hosts a
//! node through the C ABI: what it posts as its publication, and the acts
//! on the nodes of its process, served on an operate listener of its own
//! (`runtime::plane::Listener` over a `runtime::plane::Board`) — on the
//! network inside mutual TLS, or on this machine's local endpoint.
//!
//! A handle owns its listener and its board, and one call stops and frees
//! them. A program that gathers its cluster posts the cluster's
//! publication beside its own, which the listener answers the cluster's
//! from ([`cluster`]).
#![expect(
    unsafe_code,
    reason = "each export reads what a hosting program hands over and writes its answer where \
              it was told"
)]

mod cluster;

pub use cluster::xmip_operate_post_cluster_v1;

use std::sync::{Arc, OnceLock};

use abi::ffi::{Str, status};
use abi::operate::remote::Served as ServedHandle;
use configure::operate::OperateConfiguration;

use crate::Refusal;
use crate::ffi::remote::{hosted_clock, identity};
use crate::ffi::rule::refuse;
use crate::ffi::text::{scope_text, tell, texts, with_held};
use runtime::plane::{Board, Grants, Listener, Published};

/// A listener, the board it answers from, and the board it answers the
/// cluster's publication from once the program posted one.
struct Serving {
    listener: Listener,
    board: Arc<Board>,
    cluster: OnceLock<Arc<Board>>,
}

/// The callers `observers`, `operators` and `developers` list, one name a
/// line, each holding that role by its own name, as a node's `[operate]`
/// lists them and checked by the same rule
/// (`configure::operate::OperateConfiguration::grants`): a name two lists
/// name refused in words as the wrong call it is, `XMIP_E_INVALID`, apart
/// from a listener that could not start. `None` where a list is not UTF-8.
///
/// # Safety
/// Each string points at its stated length of readable bytes.
unsafe fn listed(lists: [Str<'_>; 3]) -> Option<Result<Grants, Refusal>> {
    // SAFETY: the caller upholds the header's contract on every string.
    let [observers, operators, developers] = unsafe { texts(lists) }?;
    let names = |list: &str| -> Vec<String> {
        list.lines()
            .map(str::trim)
            .filter(|name| !name.is_empty())
            .map(ToString::to_string)
            .collect()
    };
    let operate = OperateConfiguration {
        observers: names(observers),
        operators: names(operators),
        developers: names(developers),
        ..OperateConfiguration::default()
    };
    Some(Grants::hosted(&operate).map_err(Refusal::Invalid))
}

/// Serve what is posted to the handle (`xmip_operate_post_v1`) and the
/// acts on the nodes of this process on an operate listener at `listen`,
/// presenting `certificate` with `key` and taking a surface whose
/// certificate reaches `anchors`; installed grants come from the host's directory.
/// Isolated Test or Development accepts `observers`, `operators`, `developers`, one
/// name a line — and a caller no list names holds none. Audited as
/// `program`.
///
/// # Safety
/// The strings point at their stated lengths; `out` is writable; `report`
/// has room for `cap` bytes and `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_operate_serve_v2(
    listen: Str<'_>,
    certificate: Str<'_>,
    key: Str<'_>,
    anchors: Str<'_>,
    observers: Str<'_>,
    operators: Str<'_>,
    developers: Str<'_>,
    program: Str<'_>,
    out: *mut *mut ServedHandle,
    report: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        let (strings, lists) = (
            [listen, certificate, key, anchors, program],
            [observers, operators, developers],
        );
        // SAFETY: the caller upholds the header's contract on every string.
        let (Some([listen, certificate, key, anchors, program]), Some(grants)) =
            (unsafe { texts(strings) }, unsafe { listed(lists) })
        else {
            return status::MALFORMED;
        };
        let audit = crate::ffi::audit::program(program, None);
        let board = Arc::new(Board::default());
        let published: Arc<dyn Published> = Arc::clone(&board) as Arc<dyn Published>;
        let started = grants.and_then(|grants| {
            let identity = identity(certificate, key, anchors)
                .map_err(|failed| Refusal::io_said(failed.message))?;
            let bound = std::net::TcpListener::bind(listen)?;
            Listener::start(bound, &identity, published, grants, &audit, hosted_clock())
                .map_err(Refusal::io_said)
        });
        // SAFETY: `out`, `report` and `out_len` per the contract.
        unsafe { handed(started, board, out, (report, cap, out_len)) }
    })
}

/// Serve the same on this machine's local endpoint called `local` — a
/// named pipe on Windows, a Unix domain socket elsewhere — each caller the
/// account its process runs as, checked against the same directory
/// as the TLS listener (ADR-0014, amendment 2026-10-13; ADR-0009, amendment
/// 2026-11-07). Audited as `program`.
///
/// # Safety
/// The strings point at their stated lengths; `out` is writable; `report`
/// has room for `cap` bytes and `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_operate_serve_local_v2(
    local: Str<'_>,
    observers: Str<'_>,
    operators: Str<'_>,
    developers: Str<'_>,
    program: Str<'_>,
    out: *mut *mut ServedHandle,
    report: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        let (strings, lists) = ([local, program], [observers, operators, developers]);
        // SAFETY: the caller upholds the header's contract on every string.
        let (Some([local, program]), Some(grants)) =
            (unsafe { texts(strings) }, unsafe { listed(lists) })
        else {
            return status::MALFORMED;
        };
        let audit = crate::ffi::audit::program(program, None);
        let board = Arc::new(Board::default());
        let published: Arc<dyn Published> = Arc::clone(&board) as Arc<dyn Published>;
        let admitting = runtime::plane::local::Admitting::default();
        let started = grants.and_then(|grants| {
            Listener::local(local, admitting, published, grants, &audit, hosted_clock())
                .map_err(Refusal::io_said)
        });
        // SAFETY: `out`, `report` and `out_len` per the contract.
        unsafe { handed(started, board, out, (report, cap, out_len)) }
    })
}

/// A listener started, as a handle in `out`, or why not in `report` with
/// its refusal's status.
///
/// # Safety
/// `out` is writable; `report` has room for `cap` bytes; `out_len` is
/// writable.
unsafe fn handed(
    started: Result<Listener, Refusal>,
    board: Arc<Board>,
    out: *mut *mut ServedHandle,
    (report, cap, out_len): (*mut u8, usize, *mut usize),
) -> i32 {
    let (serving, said) = match started {
        Ok(listener) => {
            let serving = Box::new(Serving {
                listener,
                board,
                cluster: OnceLock::new(),
            });
            (
                Box::into_raw(serving).cast::<ServedHandle>(),
                Ok(String::new()),
            )
        }
        Err(refused) => (core::ptr::null_mut(), Err(refused)),
    };
    // SAFETY: `out` is writable per the contract.
    unsafe { *out = serving };
    // SAFETY: `report` has room for `cap` bytes and `out_len` is writable,
    // per the contract.
    unsafe { tell(said, report, cap, out_len) }
}

/// Where a served listener listens: `host:port`, or the local endpoint's
/// path.
///
/// # Safety
/// `served` is a live handle; `out` has room for `cap` bytes; `out_len` is
/// writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_operate_served_address_v1(
    served: *const ServedHandle,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    let told = |serving: &Serving| {
        // SAFETY: `out` has room for `cap` bytes and `out_len` is writable,
        // per the contract above.
        unsafe { refuse(&serving.listener.address(), out, cap, out_len) };
        status::OK
    };
    // SAFETY: `served` is a live handle per the contract above.
    abi::guarded(status::PANIC, || unsafe {
        with_held(served, status::INVALID, told)
    })
}

/// Post `publication`, the text a publication file holds, as what the
/// listener answers: a new revision where it differs from the last, and
/// every surface following told.
///
/// # Safety
/// `served` is a live handle; `publication` points at its stated length.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_operate_post_v1(
    served: *const ServedHandle,
    publication: Str<'_>,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    abi::guarded(status::PANIC, || unsafe {
        posted(served, publication, |serving| &serving.board)
    })
}

/// `publication` posted to the board `board` picks of what `served` holds:
/// `XMIP_E_INVALID` for no handle, `XMIP_E_MALFORMED` for a publication
/// that is not UTF-8. The node's post and the cluster's are each this call.
///
/// # Safety
/// `served` is null or a live handle; `publication` points at its stated
/// length.
unsafe fn posted(
    served: *const ServedHandle,
    publication: Str<'_>,
    board: impl FnOnce(&Serving) -> &Board,
) -> i32 {
    let post = |serving: &Serving| {
        // SAFETY: `publication` points at its stated length per the contract
        // above.
        let Some(text) = (unsafe { scope_text(publication) }) else {
            return status::MALFORMED;
        };
        board(serving).post(text.to_string());
        status::OK
    };
    // SAFETY: `served` is null or a live handle per the contract above.
    unsafe { with_held(served, status::INVALID, post) }
}

/// Stop a served listener and release it.
///
/// # Safety
/// `served` is null or a handle `xmip_operate_serve_v2` or
/// `xmip_operate_serve_local_v2` returned and nobody freed.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_operate_serve_stop_v1(served: *mut ServedHandle) {
    abi::guarded((), || {
        if !served.is_null() {
            // SAFETY: per the contract above, the box this handle was made
            // from, freed once.
            let mut serving = unsafe { Box::from_raw(served.cast::<Serving>()) };
            serving.listener.stop();
        }
    });
}

#[cfg(test)]
mod tests {
    //! Sections 17 and 18 across the C boundary, as a surface in another
    //! language calls them: an operate listener this process serves, a
    //! publication posted to it, a remote opened on it, the publication
    //! read, the follow waited on, an act refused by role, the follow ended
    //! and every handle freed — and each export's signature held to the
    //! header's.

    use std::time::{Duration, Instant};

    use abi::ffi::status;
    use abi::operate::remote::{Remote, Served};

    use super::*;
    use crate::ffi::remote::{
        xmip_remote_act_v1, xmip_remote_end_v1, xmip_remote_free_v1, xmip_remote_open_v1,
        xmip_remote_publication_v1, xmip_remote_wait_v1,
    };
    use crate::ffi::security_role::{
        xmip_act_admitted_v1, xmip_caller_hold_v1, xmip_caller_named_v1, xmip_caller_process_v1,
        xmip_caller_release_v1, xmip_security_role_named_v1, xmip_security_role_words_v1,
    };
    use runtime::fixture::Authority;

    #[test]
    fn every_export_has_the_headers_signature() {
        use abi::operate::remote as header;
        let _: header::OpenFn = xmip_remote_open_v1;
        let _: header::PublicationFn = xmip_remote_publication_v1;
        let _: header::ClusterFn = crate::ffi::remote::xmip_remote_cluster_v1;
        let _: header::WaitFn = xmip_remote_wait_v1;
        let _: header::ActFn = xmip_remote_act_v1;
        let _: header::EndFn = xmip_remote_end_v1;
        let _: header::FreeFn = xmip_remote_free_v1;
        let _: header::ServeFn = xmip_operate_serve_v2;
        let _: header::ServeLocalFn = xmip_operate_serve_local_v2;
        let _: header::OpenLocalFn = crate::ffi::remote::xmip_remote_open_local_v1;
        let _: abi::operate::secret::SecretFn = crate::ffi::remote::xmip_secret_v1;
        let _: abi::operate::secret::SecretsFn = crate::ffi::remote::xmip_secrets_v1;
        let _: header::ServedAddressFn = xmip_operate_served_address_v1;
        let _: header::PostFn = xmip_operate_post_v1;
        let _: header::PostClusterFn = xmip_operate_post_cluster_v1;
        let _: header::ServeStopFn = xmip_operate_serve_stop_v1;
        let _: header::SecurityRoleNamedFn = xmip_security_role_named_v1;
        let _: header::SecurityRoleWordsFn = xmip_security_role_words_v1;
        let _: header::ActAdmittedFn = xmip_act_admitted_v1;
        let _: header::CallerHoldFn = xmip_caller_hold_v1;
        let _: header::CallerReleaseFn = xmip_caller_release_v1;
        let _: header::CallerNamedFn = xmip_caller_named_v1;
        let _: header::CallerProcessFn = xmip_caller_process_v1;
    }

    #[test]
    fn a_node_served_through_the_boundary_is_read_followed_and_refuses_an_observers_act() {
        let authority = Authority::new();
        let (served, address) = served_one(&authority);
        let remote = opened_on(&authority, &address);
        read_and_followed(served, remote);
        refused_as_an_observer(remote);

        let ended = Instant::now();
        // SAFETY: `remote` is live.
        unsafe { xmip_remote_end_v1(remote) };
        // SAFETY: `remote` is live, and freed once.
        unsafe { xmip_remote_free_v1(remote) };
        // SAFETY: `served` is live, and stopped once.
        unsafe { xmip_operate_serve_stop_v1(served) };
        assert!(
            ended.elapsed() < Duration::from_secs(1),
            "{:?}",
            ended.elapsed()
        );
    }

    /// A node served on a loopback port with one publication posted: its
    /// handle, and the address a surface opens.
    fn served_one(authority: &Authority) -> (*mut Served, String) {
        let (certificate, key, anchors) = authority.pem("node");
        let mut report = vec![0u8; 4096];
        let mut length = 0usize;
        let mut served: *mut Served = std::ptr::null_mut();
        // SAFETY: every pointer is to live storage of its stated size.
        let code = unsafe {
            xmip_operate_serve_v2(
                Str::new("127.0.0.1:0"),
                Str::new(&certificate),
                Str::new(&key),
                Str::new(&anchors),
                Str::new("CN=surface\n"),
                Str::empty(),
                Str::empty(),
                Str::new("plane-exports-test"),
                &raw mut served,
                report.as_mut_ptr(),
                report.len(),
                &raw mut length,
            )
        };
        assert_eq!(
            code,
            status::OK,
            "{}",
            String::from_utf8_lossy(&report[..length])
        );
        // SAFETY: `served` is live.
        let posted = unsafe { xmip_operate_post_v1(served, Str::new("source = \"one\"\n")) };
        assert_eq!(posted, status::OK);
        let mut address = vec![0u8; 256];
        // SAFETY: as above.
        let code = unsafe {
            xmip_operate_served_address_v1(
                served,
                address.as_mut_ptr(),
                address.len(),
                &raw mut length,
            )
        };
        assert_eq!(code, status::OK);
        (
            served,
            String::from_utf8_lossy(&address[..length]).to_string(),
        )
    }

    /// A remote opened on `address` as the surface's certificate.
    fn opened_on(authority: &Authority, address: &str) -> *mut Remote {
        let (certificate, key, anchors) = authority.pem("surface");
        let mut report = vec![0u8; 4096];
        let mut length = 0usize;
        let mut remote: *mut Remote = std::ptr::null_mut();
        // SAFETY: every pointer is to live storage of its stated size.
        let code = unsafe {
            xmip_remote_open_v1(
                Str::new(address),
                Str::new(&certificate),
                Str::new(&key),
                Str::new(&anchors),
                &raw mut remote,
                report.as_mut_ptr(),
                report.len(),
                &raw mut length,
            )
        };
        assert_eq!(
            code,
            status::OK,
            "{}",
            String::from_utf8_lossy(&report[..length])
        );
        remote
    }

    /// The publication read through `remote`, whole after a buffer too
    /// small, and the next one `served` posts followed within a second.
    fn read_and_followed(served: *mut Served, remote: *mut Remote) {
        let mut report = vec![0u8; 4096];
        let mut length = 0usize;
        // A buffer too small keeps the text whole for the next call.
        let mut revision = 0u64;
        let mut small = vec![0u8; 4];
        // SAFETY: a live remote; every pointer is to live storage of its
        // stated size.
        let code = unsafe {
            xmip_remote_publication_v1(
                remote,
                small.as_mut_ptr(),
                small.len(),
                &raw mut length,
                &raw mut revision,
            )
        };
        assert_eq!((code, length, revision), (status::TRUNCATED, 15, 1));
        let mut whole = vec![0u8; length];
        // SAFETY: as above.
        let code = unsafe {
            xmip_remote_publication_v1(
                remote,
                whole.as_mut_ptr(),
                whole.len(),
                &raw mut length,
                &raw mut revision,
            )
        };
        assert_eq!(code, status::OK);
        assert_eq!(whole, b"source = \"one\"\n");

        let (mut told, mut reachable, mut follows) = (0u64, 0u8, 9u32);
        // SAFETY: as above.
        let code = unsafe {
            xmip_remote_wait_v1(
                remote,
                abi::operate::remote::FOLLOWS_NODE,
                0,
                5000,
                &raw mut told,
                &raw mut revision,
                &raw mut reachable,
                &raw mut follows,
                report.as_mut_ptr(),
                report.len(),
                &raw mut length,
            )
        };
        assert_eq!((code, reachable, revision), (status::OK, 1, 1));
        let posted = Instant::now();
        // SAFETY: `served` is live.
        unsafe { xmip_operate_post_v1(served, Str::new("source = \"two\"\n")) };
        let seen = told;
        // SAFETY: as above.
        unsafe {
            xmip_remote_wait_v1(
                remote,
                abi::operate::remote::FOLLOWS_NODE,
                seen,
                5000,
                &raw mut told,
                &raw mut revision,
                &raw mut reachable,
                &raw mut follows,
                report.as_mut_ptr(),
                report.len(),
                &raw mut length,
            )
        };
        assert_eq!(revision, 2);
        assert!(posted.elapsed() < Duration::from_secs(1));
    }

    /// An act and the secrets asked through `remote` as an Observer, each
    /// refused by role.
    fn refused_as_an_observer(remote: *mut Remote) {
        let mut report = vec![0u8; 4096];
        let mut length = 0usize;
        let pause = action::SUBSCRIPTION.actions[0].id.wire();
        // SAFETY: a live remote; every pointer is to live storage of its
        // stated size.
        let code = unsafe {
            xmip_remote_act_v1(
                remote,
                0,
                Str::new(&runtime::fixture::absent_node()),
                pause,
                Str::new(r#"[{"target":"orders","expected":"active"}]"#),
                report.as_mut_ptr(),
                report.len(),
                &raw mut length,
            )
        };
        assert_eq!(code, status::OK);
        let answer: serde_json::Value =
            serde_json::from_slice(&report[..length]).expect("the act's results should be JSON");
        assert_eq!(answer["results"][0]["status"], status::AUTH);
        let refused = answer["results"][0]["said"].as_str().unwrap_or_default();
        assert!(refused.starts_with("REFUSED. CN=surface"), "{refused}");

        // A secret is an act as any is: refused by role, and never said back.
        // SAFETY: as above.
        let code = unsafe {
            crate::ffi::remote::xmip_secret_v1(
                remote,
                0,
                Str::new(&runtime::fixture::absent_node()),
                Str::new("partner-x"),
                Str::new("password"),
                Str::new("not-a-real-value"),
                report.as_mut_ptr(),
                report.len(),
                &raw mut length,
            )
        };
        assert_eq!(code, status::AUTH);
        let said = String::from_utf8_lossy(&report[..length]).to_string();
        // Decided before the call is read: by its method, never its contents.
        assert!(
            said.contains("may not set a secret") && !said.contains("not-a-real-value"),
            "{said}"
        );
        // SAFETY: as above.
        let code = unsafe {
            crate::ffi::remote::xmip_secrets_v1(
                remote,
                0,
                Str::new(&runtime::fixture::absent_node()),
                report.as_mut_ptr(),
                report.len(),
                &raw mut length,
            )
        };
        assert_eq!(code, status::NOT_FOUND, "metadata allowed, target absent");
    }

    #[test]
    fn a_name_two_lists_name_is_refused_in_words_as_a_wrong_call_and_nothing_is_served() {
        let mut report = vec![0u8; 4096];
        let mut length = 0usize;
        let mut served: *mut Served = std::ptr::null_mut();
        // SAFETY: every pointer is to live storage of its stated size.
        let code = unsafe {
            xmip_operate_serve_local_v2(
                Str::new("xmip-served-twice-test"),
                Str::new("CN=alice\n"),
                Str::new("\ncn=ALICE\n"),
                Str::empty(),
                Str::new("plane-exports-test"),
                &raw mut served,
                report.as_mut_ptr(),
                report.len(),
                &raw mut length,
            )
        };
        let said = String::from_utf8_lossy(&report[..length]).to_string();
        assert_eq!(code, status::INVALID, "{said}");
        assert!(said.contains("under observers and operators"), "{said}");
        assert!(served.is_null());
    }
}
