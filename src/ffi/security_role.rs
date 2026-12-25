//! `xmip_operate.h` section 18: the role a caller holds, the callers the
//! runtime proved, held behind opaque handles (`runtime::plane::held`), and
//! the one check every act passes (`runtime::plane::role`, ADR-0009),
//! forwarded, so the .NET surfaces' gate and a node's operate listener
//! refuse in the same words and no host's word is a caller. Pure in the
//! sense of section 7: no object handle, any thread.
#![expect(
    unsafe_code,
    reason = "each export reads the words a surface hands over and writes its answer where it \
              was told"
)]

use abi::ffi::{Str, status};

use crate::Refusal;
use crate::ffi::rule::refuse;
use crate::ffi::text::{scope_text, tell, texts};
use runtime::plane::held;
use runtime::plane::role::{Role, act_admitted};

/// Role from the installed directory, for this proof and this cluster only.
///
/// # Safety
/// The cluster points to readable bytes and out is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_directory_role_v1(
    caller: u64,
    cluster: Str<'_>,
    out: *mut i32,
) -> i32 {
    use configure::directory::{INSTALLED, Identity};
    abi::guarded(status::PANIC, || {
        // SAFETY: the caller upholds the string contract.
        let Some(cluster) = (unsafe { scope_text(cluster) }) else {
            return status::MALFORMED;
        };
        let (Ok(Some(snapshot)), Some(proof)) = (&*INSTALLED, held::proof(caller)) else {
            return status::AUTH;
        };
        if !proof.identity().verified.is_proven() {
            return status::AUTH;
        }
        let hash;
        let identity = if let Some(leaf) = proof.leaf() {
            hash = codec::hex::encode(&codec::digest::sha256(leaf));
            Identity::Certificate(&hash)
        } else {
            Identity::Account(&proof.identity().value)
        };
        let now = runtime::plane::handle::now();
        let Some(level) = snapshot.role(identity, cluster, now) else {
            return status::AUTH;
        };
        // SAFETY: the caller supplies writable storage.
        unsafe { *out = level };
        status::OK
    })
}

/// The role a word names, Observer for any other.
///
/// # Safety
/// `word` points at its stated length of readable bytes; `out` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_security_role_named_v1(word: Str<'_>, out: *mut i32) -> i32 {
    abi::guarded(status::PANIC, || {
        // SAFETY: the caller upholds the header's contract on `word`.
        let Some(word) = (unsafe { scope_text(word) }) else {
            return status::MALFORMED;
        };
        // SAFETY: `out` is writable per the contract.
        unsafe { *out = Role::named(word) as i32 };
        status::OK
    })
}

/// What a role is called, and what it may do in the words a badge uses;
/// each static.
///
/// # Safety
/// `out_word` and `out_description` are writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_security_role_words_v1(
    role: i32,
    out_word: *mut Str<'_>,
    out_description: *mut Str<'_>,
) -> i32 {
    abi::guarded(status::PANIC, || {
        let Some(role) = Role::from_wire(role) else {
            return status::INVALID;
        };
        // SAFETY: `out_word` is writable per the contract.
        unsafe { *out_word = Str::new(role.word()) };
        // SAFETY: `out_description` is writable per the contract.
        unsafe { *out_description = Str::new(role.describe()) };
        status::OK
    })
}

/// Whether the caller the handle `caller` holds — one the runtime handed
/// out (`xmip_caller_proven_v1`, `xmip_caller_hold_v1`,
/// `xmip_caller_process_v1`); 0, or one unknown, released, revoked or
/// expired, for no one — holding `role` may `act` on `target`: `XMIP_OK`
/// with nothing said, or `XMIP_E_AUTH` with the refusal in `said`.
///
/// # Safety
/// The strings point at their stated lengths; `said` has room for `cap`
/// bytes and `said_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_act_admitted_v1(
    caller: u64,
    role: i32,
    act: Str<'_>,
    target: Str<'_>,
    said: *mut u8,
    cap: usize,
    said_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        let strings = [act, target];
        // SAFETY: the caller upholds the header's contract on every string.
        let Some([act, target]) = (unsafe { texts(strings) }) else {
            return status::MALFORMED;
        };
        let Some(role) = Role::from_wire(role) else {
            return status::INVALID;
        };
        let admitted = act_admitted(caller, role, (act, target))
            .map(|()| String::new())
            .map_err(Refusal::Auth);
        // SAFETY: `said` has room for `cap` bytes and `said_len` is
        // writable, per the contract.
        unsafe { tell(admitted, said, cap, said_len) }
    })
}

/// Another holder of the caller `caller` holds: a handle of its own in
/// `out_caller`, for as long and revoked by the same, which this holder
/// releases. `XMIP_OK`; `XMIP_E_AUTH` with 0 where `caller` is no one.
///
/// # Safety
/// `out_caller` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_caller_hold_v1(caller: u64, out_caller: *mut u64) -> i32 {
    abi::guarded(status::PANIC, || {
        let again = held::again(caller);
        // SAFETY: `out_caller` is writable per the contract.
        unsafe { *out_caller = again };
        if again == 0 { status::AUTH } else { status::OK }
    })
}

/// Release `caller`: no one after. Releasing 0, or one not held, does
/// nothing.
#[unsafe(no_mangle)]
pub extern "C" fn xmip_caller_release_v1(caller: u64) {
    abi::guarded((), || {
        held::release(caller);
    });
}

/// Who the caller `caller` holds is, for a host to show and a directory to
/// look its role up by: the identity the authentication gate answered,
/// empty for no one. Never a caller itself: an act takes the handle.
///
/// # Safety
/// `out` has room for `cap` bytes and `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_caller_named_v1(
    caller: u64,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        let name = held::proven(caller).map_or_default(|caller| caller.value);
        // SAFETY: `out` has room for `cap` bytes and `out_len` is writable,
        // per the contract.
        unsafe { refuse(&name, out, cap, out_len) };
        status::OK
    })
}

/// The caller this process is: the account it runs as, read from the
/// operating system — its own token on Windows, its effective user on Unix,
/// never the environment — run through the authentication gate as
/// `peer-credentials` (`plane::caller::local`) and held as long as its
/// holder keeps it; the handle in `out_caller`, the identity in `out` for
/// display. `XMIP_OK`; `XMIP_E_AUTH` with 0 and the refusal in `out`. A
/// node's build only.
///
/// # Safety
/// `out_caller` is writable; `out` has room for `cap` bytes and `out_len`
/// is writable.
#[cfg(feature = "node")]
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_caller_process_v1(
    out_caller: *mut u64,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        let proven = runtime::plane::local::running_as()
            .and_then(|account| runtime::plane::caller::local(&account));
        let (handle, told) = match proven {
            Ok(caller) => {
                let name = caller.value.clone();
                match held::hold(caller, None, None, None) {
                    0 => (
                        0,
                        Err(Refusal::Auth(format!("REFUSED. {name} is not held"))),
                    ),
                    handle => (handle, Ok(name)),
                }
            }
            Err(refused) => (0, Err(Refusal::Auth(refused))),
        };
        // SAFETY: `out_caller` is writable per the contract.
        unsafe { *out_caller = handle };
        // SAFETY: `out` has room for `cap` bytes and `out_len` is writable,
        // per the contract.
        unsafe { tell(told, out, cap, out_len) }
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    fn asked(caller: u64, role: i32) -> (i32, String) {
        let mut said = vec![0u8; 512];
        let mut length = 0usize;
        // SAFETY: every pointer is to live, writable storage of its size.
        let code = unsafe {
            xmip_act_admitted_v1(
                caller,
                role,
                Str::new("pause"),
                Str::new("x"),
                said.as_mut_ptr(),
                said.len(),
                &raw mut length,
            )
        };
        (code, String::from_utf8_lossy(&said[..length]).to_string())
    }

    fn named(caller: u64) -> String {
        let mut out = vec![0u8; 512];
        let mut length = 0usize;
        // SAFETY: as above.
        let code = unsafe { xmip_caller_named_v1(caller, out.as_mut_ptr(), 512, &raw mut length) };
        assert_eq!(code, status::OK);
        String::from_utf8_lossy(&out[..length]).to_string()
    }

    #[test]
    fn the_gate_takes_a_held_caller_and_refuses_an_observer_in_the_one_sentence() {
        use context::{AuthenticatedIdentity, Verified};
        use xcore::Established;
        use xcore::mechanism::stand_in;
        let identity = AuthenticatedIdentity::new(
            stand_in::mutual_tls(),
            "CN=a",
            Established::Passed,
            Verified::Proven,
        );
        let a = held::hold(identity, None, None, None);
        let (code, sentence) = asked(a, 0);
        assert_eq!(code, status::AUTH);
        assert!(sentence.starts_with("REFUSED. CN=a may not pause x: CN=a is Observer"));
        assert_eq!(asked(a, 1), (status::OK, String::new()));
        assert_eq!(named(a), "CN=a");

        // Another holder outlives the first's release.
        let mut circuit = 0u64;
        // SAFETY: `circuit` is writable.
        let held = unsafe { xmip_caller_hold_v1(a, &raw mut circuit) };
        assert_eq!(held, status::OK);
        xmip_caller_release_v1(a);
        assert_eq!(asked(circuit, 1).0, status::OK);
        xmip_caller_release_v1(circuit);

        // No one: released, never handed out, or 0, whatever the role.
        for nobody in [a, circuit, 0, 0x5eed] {
            let (code, sentence) = asked(nobody, 2);
            assert_eq!(code, status::AUTH);
            assert!(sentence.starts_with("REFUSED. Nothing proved who asks to pause x"));
            assert_eq!(named(nobody), "");
            let mut again = 7u64;
            // SAFETY: `again` is writable.
            let code = unsafe { xmip_caller_hold_v1(nobody, &raw mut again) };
            assert_eq!((code, again), (status::AUTH, 0));
        }
    }

    #[cfg(feature = "node")]
    #[test]
    fn this_process_is_the_account_the_system_names_held_and_proven() {
        let mut caller = 0u64;
        let mut out = vec![0u8; 512];
        let mut length = 0usize;
        // SAFETY: every pointer is to live, writable storage of its size.
        let code = unsafe {
            xmip_caller_process_v1(&raw mut caller, out.as_mut_ptr(), 512, &raw mut length)
        };
        let name = String::from_utf8_lossy(&out[..length]).to_string();
        assert_eq!(code, status::OK, "{name}");
        assert_ne!(caller, 0);
        assert_eq!(named(caller), name);
        assert_eq!(asked(caller, 1).0, status::OK);
        xmip_caller_release_v1(caller);
        assert_eq!(asked(caller, 1).0, status::AUTH);
    }

    #[test]
    fn a_word_names_its_role_and_a_role_its_words() {
        let mut role = -1;
        // SAFETY: `role` is writable.
        let named = unsafe { xmip_security_role_named_v1(Str::new("Operator"), &raw mut role) };
        assert_eq!(named, status::OK);
        assert_eq!(role, 1);
        let (mut word, mut described) = (Str::empty(), Str::empty());
        // SAFETY: both are writable.
        let code = unsafe { xmip_security_role_words_v1(2, &raw mut word, &raw mut described) };
        assert_eq!(code, status::OK);
        assert_eq!(word.len, "Developer".len());
        // SAFETY: as above.
        let unknown = unsafe { xmip_security_role_words_v1(9, &raw mut word, &raw mut described) };
        assert_eq!(unknown, status::INVALID);
    }
}
