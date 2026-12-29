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
/// them. Each kind is one of the header's statuses, and a status a surface
/// decides by is never read from the words.
#[derive(Debug)]
pub enum Refusal {
    /// The call was wrong, and the same call is refused again:
    /// `XMIP_E_INVALID`.
    Invalid(String),
    /// What the call asks is not done by what it asks it of:
    /// `XMIP_E_UNSUPPORTED`.
    Unsupported(String),
    /// What the call asks is not done in the state it found: `XMIP_E_STATE`.
    State(String),
    /// What the call names is not there: `XMIP_E_NOT_FOUND`.
    NotFound(String),
    /// A text handed over that does not read as what it should be:
    /// `XMIP_E_MALFORMED`.
    Malformed(String),
    /// Storage, a socket or the rest of the machine did not do what was
    /// asked: `XMIP_E_IO`. Said as `"<said>: <cause>"` where the operating
    /// system gave its cause, as the cause alone where there are no words
    /// beside it, and as `said` alone where another crate said it in words.
    Io {
        said: String,
        cause: Option<io::Error>,
    },
    /// What the call needs did not answer, and may later:
    /// `XMIP_E_UNAVAILABLE`.
    Unavailable(String),
    /// Who asked may not: `XMIP_E_AUTH`.
    Auth(String),
    /// Sent, and never answered: it may have been done, and whoever asked
    /// looks before asking again. `XMIP_E_TRUNCATED`.
    Uncertain(String),
    /// The machine had no room for what the call needs, a thread or a
    /// buffer: `XMIP_E_CAPACITY`.
    Capacity(String),
    /// What this library does went wrong, a defect: `XMIP_E_INTERNAL`.
    Internal(String),
}

impl Refusal {
    /// The words `said` and the operating system's `cause`, when reading or
    /// writing storage failed.
    #[must_use]
    pub fn io(said: impl fmt::Display, cause: io::Error) -> Self {
        Self::Io {
            said: said.to_string(),
            cause: Some(cause),
        }
    }

    /// Storage, or the machine, not doing what was asked, as another crate
    /// said it in words alone.
    #[must_use]
    pub const fn io_said(said: String) -> Self {
        Self::Io { said, cause: None }
    }

    /// The header's status for this refusal (section 3).
    #[must_use]
    pub const fn status(&self) -> i32 {
        match self {
            Self::Invalid(_) => status::INVALID,
            Self::Unsupported(_) => status::UNSUPPORTED,
            Self::State(_) => status::STATE,
            Self::NotFound(_) => status::NOT_FOUND,
            Self::Malformed(_) => status::MALFORMED,
            Self::Io { .. } => status::IO,
            Self::Unavailable(_) => status::UNAVAILABLE,
            Self::Auth(_) => status::AUTH,
            Self::Uncertain(_) => status::TRUNCATED,
            Self::Capacity(_) => status::CAPACITY,
            Self::Internal(_) => status::INTERNAL,
        }
    }
}

impl fmt::Display for Refusal {
    fn fmt(&self, f: &mut fmt::Formatter<'_>) -> fmt::Result {
        match self {
            Self::Invalid(said)
            | Self::Unsupported(said)
            | Self::State(said)
            | Self::NotFound(said)
            | Self::Malformed(said)
            | Self::Unavailable(said)
            | Self::Auth(said)
            | Self::Uncertain(said)
            | Self::Capacity(said)
            | Self::Internal(said)
            | Self::Io { said, cause: None } => f.write_str(said),
            Self::Io {
                said,
                cause: Some(cause),
            } if said.is_empty() => write!(f, "{cause}"),
            Self::Io {
                said,
                cause: Some(cause),
            } => write!(f, "{said}: {cause}"),
        }
    }
}

impl std::error::Error for Refusal {
    fn source(&self) -> Option<&(dyn std::error::Error + 'static)> {
        match self {
            Self::Io {
                cause: Some(cause), ..
            } => Some(cause),
            Self::Invalid(_)
            | Self::Unsupported(_)
            | Self::State(_)
            | Self::NotFound(_)
            | Self::Malformed(_)
            | Self::Io { cause: None, .. }
            | Self::Unavailable(_)
            | Self::Auth(_)
            | Self::Uncertain(_)
            | Self::Capacity(_)
            | Self::Internal(_) => None,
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

/// What the operating system refused, said as it said it, its cause kept.
impl From<io::Error> for Refusal {
    fn from(cause: io::Error) -> Self {
        Self::Io {
            said: String::new(),
            cause: Some(cause),
        }
    }
}

#[cfg(test)]
mod tests {
    use std::assert_matches;

    use super::*;

    #[test]
    fn each_kind_answers_its_own_status_and_an_io_failure_keeps_its_cause() {
        let full = Refusal::io(
            "/x/a.sql",
            io::Error::new(io::ErrorKind::StorageFull, "no space left on device"),
        );

        assert_eq!(full.status(), status::IO);
        assert_eq!(full.to_string(), "/x/a.sql: no space left on device");
        assert_matches!(std::error::Error::source(&full), Some(_));
        assert_eq!(Refusal::from("wrong").status(), status::INVALID);
        for (refusal, code) in [
            (Refusal::Unsupported(String::new()), status::UNSUPPORTED),
            (Refusal::State(String::new()), status::STATE),
            (
                Refusal::NotFound("no node n".to_string()),
                status::NOT_FOUND,
            ),
            (
                Refusal::Malformed("not JSON".to_string()),
                status::MALFORMED,
            ),
            (Refusal::Unavailable(String::new()), status::UNAVAILABLE),
            (Refusal::Auth(String::new()), status::AUTH),
            (Refusal::Capacity(String::new()), status::CAPACITY),
            (Refusal::Internal(String::new()), status::INTERNAL),
        ] {
            assert_eq!(refusal.status(), code, "{refusal:?}");
        }
    }

    #[test]
    fn an_io_failure_is_said_in_its_words_its_cause_or_both() {
        let said = Refusal::io_said("FAILED: Xmip Storage did not answer".to_string());
        assert_eq!(
            (said.status(), said.to_string().as_str()),
            (status::IO, "FAILED: Xmip Storage did not answer")
        );
        assert_matches!(std::error::Error::source(&said), None);

        let refused = Refusal::from(io::Error::new(io::ErrorKind::AddrInUse, "in use"));
        assert_eq!(
            (refused.status(), refused.to_string().as_str()),
            (status::IO, "in use")
        );
        assert_matches!(std::error::Error::source(&refused), Some(_));
    }
}
