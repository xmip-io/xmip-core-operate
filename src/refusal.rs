//! Why an operation was not done, as a surface is told it: the words, and
//! which of the header's statuses they are (`xmip_operate.h` section 3).
//! Every operation of this crate fails with a [`Refusal`], and every export
//! answers its [`Refusal::status`] with its words, so a full disk is said
//! `XMIP_E_IO` and a wrong call `XMIP_E_INVALID`, never both the same.
//!
//! The words are what every surface shows and its tests read, kept as each
//! operation wrote them before the type existed (a refusal sentence starts
//! `REFUSED:` where the operation said so), so they are not lowercase.

use core::fmt;
use std::io;

use abi::ffi::status;

/// Why an operation was not done: its words, and the header's status for
/// them.
#[derive(Debug)]
#[non_exhaustive]
pub enum Refusal {
    /// The call was wrong, and the same call is refused again:
    /// `XMIP_E_INVALID`.
    Invalid(String),
    /// What the call names is not there: `XMIP_E_NOT_FOUND`.
    NotFound(String),
    /// A text handed over that does not read as what it should be:
    /// `XMIP_E_MALFORMED`.
    Malformed(String),
    /// Storage did not do what was asked: `XMIP_E_IO`. Said as
    /// `"<said>: <cause>"`.
    Io { said: String, cause: io::Error },
}

impl Refusal {
    /// The words `said` and the operating system's `cause`, when reading or
    /// writing storage failed.
    #[must_use]
    pub fn io(said: impl fmt::Display, cause: io::Error) -> Self {
        Self::Io {
            said: said.to_string(),
            cause,
        }
    }

    /// The header's status for this refusal (section 3).
    #[must_use]
    pub const fn status(&self) -> i32 {
        match self {
            Self::Invalid(_) => status::INVALID,
            Self::NotFound(_) => status::NOT_FOUND,
            Self::Malformed(_) => status::MALFORMED,
            Self::Io { .. } => status::IO,
        }
    }
}

impl fmt::Display for Refusal {
    fn fmt(&self, f: &mut fmt::Formatter<'_>) -> fmt::Result {
        match self {
            Self::Invalid(said) | Self::NotFound(said) | Self::Malformed(said) => f.write_str(said),
            Self::Io { said, cause } => write!(f, "{said}: {cause}"),
        }
    }
}

impl std::error::Error for Refusal {
    fn source(&self) -> Option<&(dyn std::error::Error + 'static)> {
        match self {
            Self::Io { cause, .. } => Some(cause),
            Self::Invalid(_) | Self::NotFound(_) | Self::Malformed(_) => None,
        }
    }
}

/// A refusal another crate said in words alone (the runtime's, configure's):
/// the call was wrong, as every export answered before a refusal had a kind.
impl From<String> for Refusal {
    fn from(said: String) -> Self {
        Self::Invalid(said)
    }
}

/// As [`From<String>`](#impl-From<String>-for-Refusal), for a refusal written
/// in place.
impl From<&str> for Refusal {
    fn from(said: &str) -> Self {
        Self::Invalid(said.to_string())
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn each_kind_answers_its_own_status_and_an_io_failure_keeps_its_cause() {
        let full = Refusal::io(
            "/x/a.sql",
            io::Error::new(io::ErrorKind::StorageFull, "no space left on device"),
        );

        assert_eq!(full.status(), status::IO);
        assert_eq!(full.to_string(), "/x/a.sql: no space left on device");
        assert!(std::error::Error::source(&full).is_some());
        assert_eq!(Refusal::from("wrong").status(), status::INVALID);
        assert_eq!(
            Refusal::NotFound("no node n".to_string()).status(),
            status::NOT_FOUND
        );
        assert_eq!(
            Refusal::Malformed("not JSON".to_string()).status(),
            status::MALFORMED
        );
    }
}
