//! `xmip_operate.h` section 20: a database's schema, its upgrade written
//! (open problem 41; ADR-0015, amendment 2026-10-20). The export only —
//! the schema, its versions and the scripts are `persist::storage::schema`'s;
//! `xmip database` and `Get-XmipDatabaseScript` write and render them,
//! and neither knows a table.
//!
//! In `ffi/`, the one folder of this crate that may hold unsafe code
//! (ADR-0050, amendment 2026-11-16): it reads what a surface handed over and
//! writes its answer where it was told.
#![expect(
    unsafe_code,
    reason = "the export reads the word a surface handed over and writes its answer where it \
              was told"
)]

use abi::ffi::{Str, status};
use serde_json::Value;

use crate::Refusal;
use crate::database;
use crate::ffi::text::{object, scope_text, tell};

/// `xmip_database_upgrade_v1`: [`database::upgrade`] for the database
/// server `server` names — `postgresql`, `mssql` or `mariadb` — from schema
/// version `from` to `to`, zero for this build's, as the header's JSON:
/// `{"version", "scripts": [{"name", "text"}]}`; `XMIP_E_INVALID` with the
/// refusal for a word that names no database server, or versions with no
/// upgrade between them.
///
/// # Safety
/// As the header states: `server` readable for its length, `out` room for
/// `cap` bytes, `out_len` writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_database_upgrade_v1(
    server: Str,
    from: u32,
    to: u32,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        // SAFETY: the caller upholds the header's contract on `server`.
        let Some(word) = (unsafe { scope_text(&server) }) else {
            return status::MALFORMED;
        };
        // SAFETY: `out` has room for `cap` bytes and `out_len` is writable.
        unsafe { tell(upgraded(word, from, to), out, cap, out_len) }
    })
}

/// [`database::upgrade`] as the header's JSON.
fn upgraded(word: &str, from: u32, to: u32) -> Result<String, Refusal> {
    let upgrade = database::upgrade(word, from, to)?;
    let scripts = upgrade
        .scripts
        .into_iter()
        .map(|(name, text)| object([("name", Value::from(name)), ("text", Value::from(text))]))
        .collect();
    let upgraded = object([
        ("version", Value::from(upgrade.version)),
        ("scripts", scripts),
    ]);
    Ok(upgraded.to_string())
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::ffi::text::borrow;
    use persist::storage::schema;

    fn upgrade(server: &str, from: u32, to: u32) -> (i32, String) {
        let mut buffer = vec![0u8; 4096];
        let mut length = 0usize;
        // SAFETY: a buffer of its stated room and a writable length.
        let code = unsafe {
            xmip_database_upgrade_v1(
                borrow(server),
                from,
                to,
                buffer.as_mut_ptr(),
                buffer.len(),
                &raw mut length,
            )
        };
        (
            code,
            String::from_utf8_lossy(&buffer[..length]).into_owned(),
        )
    }

    #[test]
    fn an_upgrade_is_the_schemas_and_one_that_is_none_is_refused_in_words() {
        let (code, said) = upgrade("postgresql", 1, 0);
        assert_eq!(code, status::INVALID, "{said}");
        let none = format!("1 to {} is none", schema::VERSION);
        assert!(
            said.contains(&none),
            "this build is the first release: {said}"
        );

        let (code, said) = upgrade("mongodb", 1, 2);
        assert_eq!(code, status::INVALID);
        assert!(said.contains("write postgresql, mssql, mariadb"), "{said}");
        assert!(
            !said.contains("rocksdb"),
            "an embedded engine runs no script"
        );

        let refused = upgrade("sqlite", 1, 2).1;
        assert!(
            refused.starts_with("'sqlite' is no database server"),
            "{refused}"
        );
    }
}
