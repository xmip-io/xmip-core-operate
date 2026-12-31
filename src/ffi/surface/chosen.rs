//! Section 28.2's pure exports, in section 10's shape: which surface a line
//! and a host's document choose, whether the files a remote presents are
//! named as they must be, and the sentences a surface says — a list of
//! failed Messages that is none, a line's option with nothing after it, a
//! snapshot asked to act, a local surface naming no node — and the node and
//! Send Port a scope is at.
#![expect(
    unsafe_code,
    reason = "each export reads the texts a surface handed over and writes its answer where it \
              was told"
)]

use std::collections::BTreeMap;
use std::path::{Path, PathBuf};

use abi::ffi::Str;
use serde::Deserialize;
use serde_json::{Value, json};

use crate::Refusal;
use crate::ffi::text::{answer, json_of};
use crate::surface::choice::named::Named;
use crate::surface::choice::{self, Asked, Choice, Document, SurfaceLine};
use crate::surface::failed_message_list::{XmipFailedMessageList, port_at};
use crate::surface::listener::{UNNAMED, local_refusal, remote_refusal};
use crate::surface::snapshot::NOT_ACTED;

/// The variables a host hands in place of this process's environment, each
/// null where the host has none of that name.
type Environment = BTreeMap<String, Option<String>>;

/// How a surface is asked for: by the line, by the host's table, or by one
/// cluster of its `Clusters`.
#[derive(Deserialize)]
#[serde(rename_all = "lowercase")]
enum How {
    Line,
    Host,
    Cluster,
}

/// The surface asked for, as a host asks it.
#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct DecidedAsked {
    asked: How,
    /// The cluster's place in the table's `Clusters`, where one is asked.
    cluster: Option<usize>,
    remote: Option<String>,
    local: Option<String>,
    snapshot: Option<String>,
    kept: bool,
    base: String,
    environment: Option<Environment>,
}

/// The surface asked for, `input` saying how — `{"asked":"line"|"host"|
/// "cluster","cluster":n,"remote","local","snapshot","kept","base"}` — over
/// the host's `[Xmip]` table, `argument`, as its own reader read it: the
/// choice as JSON, `{"surface":"snapshot","path"}`,
/// `{"surface":"local","endpoint"}` (null: none named) or
/// `{"surface":"remote","address","certificate","key","anchors","kept"}`;
/// the refusal, in the table's own keys, where the document does not say
/// enough.
///
/// # Safety
/// As section 10's exports.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_surface_decided_v1(
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    unsafe {
        answer(input, argument, out, cap, out_len, |input, table| {
            let asked: DecidedAsked = json_of(input, "")?;
            let document = handed(
                Document::of(table_of(table)?, PathBuf::from(asked.base)),
                asked.environment,
            );
            let how =
                match asked.asked {
                    How::Host => Asked::Host,
                    How::Cluster => Asked::Cluster(asked.cluster.ok_or_else(|| {
                        Refusal::Malformed("missing field `cluster`".to_string())
                    })?),
                    How::Line => Asked::Stated(SurfaceLine {
                        remote: asked.remote,
                        local: asked.local,
                        snapshot: asked.snapshot,
                    }),
                };
            Ok(decided(&choice::decided(&how, &document, asked.kept)?).to_string())
        })
    }
}

/// The files a remote surface presents, as a host asks them checked: the
/// paths themselves, or where its table is handed, what the table names
/// them beneath.
#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct NamedAsked {
    certificate: Option<String>,
    key: Option<String>,
    anchors: Option<String>,
    kept: bool,
    base: Option<String>,
    environment: Option<Environment>,
}

/// The files a remote surface presents and trusts, checked: the input
/// `{"certificate","key","anchors","kept"}` — paths, null where none is
/// named; `kept` where a keeper holds the key — or, where the argument is a
/// host's `[Xmip]` table as JSON, the input `{"base","environment","kept"}`
/// and the files the table names, else the environment's variables,
/// beneath `base`. The answer `{"certificate","key","anchors","kept"}`, or
/// the refusal where they are not named together or one is not there.
///
/// # Safety
/// As section 10's exports.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_surface_named_v1(
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    unsafe {
        answer(input, argument, out, cap, out_len, |input, table| {
            let asked: NamedAsked = json_of(input, "")?;
            let named = if table.trim().is_empty() {
                Named::checked(
                    asked.certificate.map(PathBuf::from),
                    asked.key.map(PathBuf::from),
                    asked.anchors.map(PathBuf::from),
                    asked.kept,
                )?
            } else {
                let base = asked
                    .base
                    .ok_or_else(|| Refusal::Malformed("missing field `base`".to_string()))?;
                let document = Document::of(table_of(table)?, PathBuf::from(base));
                handed(document, asked.environment).identity_named(asked.kept)?
            };
            let shown = |path: Option<&PathBuf>| path.map(|at| at.display().to_string());
            Ok(json!({
                "certificate": shown(named.certificate.as_ref()),
                "key": shown(named.key.as_ref()),
                "anchors": shown(named.anchors.as_ref()),
                "kept": named.kept,
            })
            .to_string())
        })
    }
}

/// The host's `[Xmip]` table as its own reader read it, none where it
/// handed none.
fn table_of(table: &str) -> Result<toml::Table, Refusal> {
    if table.trim().is_empty() {
        Ok(toml::Table::new())
    } else {
        crate::document::table_of(table)
    }
}

// `document` with the variables a host handed, read in place of this
// process's environment, each it has none of left out; as it is where none
// was handed.
fn handed(document: Document, environment: Option<Environment>) -> Document {
    match environment {
        Some(variables) => document.with_environment(
            variables
                .into_iter()
                .filter_map(|(name, value)| Some((name, value?)))
                .collect(),
        ),
        None => document,
    }
}

/// What a list of failed Messages that is none says, as a surface asks it.
#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct UnlistedAsked {
    listed: bool,
    failure: String,
    scope: String,
    source: String,
}

/// What a list of failed Messages that is none says, the input
/// `{"listed","failure","scope","source"}`: `NOT LISTED:` and why, or its
/// `FAILED:`; empty for a list.
///
/// # Safety
/// As section 10's exports.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_surface_unlisted_v1(
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    unsafe {
        answer(input, argument, out, cap, out_len, |input, _| {
            let asked: UnlistedAsked = json_of(input, "")?;
            let list = XmipFailedMessageList {
                ports: Vec::new(),
                listed: asked.listed,
                failure: asked.failure,
            };
            Ok(list.unlisted_said(&asked.scope, &asked.source))
        })
    }
}

/// The node's own scope the input is on, and the Send Port it is at or
/// beneath (`port_at`): `{"node","port"}`, each empty where there is none.
///
/// # Safety
/// As section 10's exports.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_surface_port_at_v1(
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    unsafe {
        answer(input, argument, out, cap, out_len, |scope, _| {
            let (node, port) = port_at(scope);
            Ok(json!({ "node": node, "port": port }).to_string())
        })
    }
}

/// Why a line naming `--remote` with the input after it cannot be obeyed;
/// empty where it can.
///
/// # Safety
/// As section 10's exports.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_surface_remote_refusal_v1(
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    unsafe {
        answer(input, argument, out, cap, out_len, |address, _| {
            Ok(remote_refusal(Some(address))
                .unwrap_or_default()
                .to_string())
        })
    }
}

/// Why a line naming `--local` with the input after it cannot be obeyed;
/// empty where it can.
///
/// # Safety
/// As section 10's exports.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_surface_local_refusal_v1(
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    unsafe {
        answer(input, argument, out, cap, out_len, |endpoint, _| {
            Ok(local_refusal(Some(endpoint))
                .unwrap_or_default()
                .to_string())
        })
    }
}

/// Why a snapshot takes no act.
///
/// # Safety
/// As section 10's exports.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_surface_not_acted_v1(
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    unsafe {
        answer(input, argument, out, cap, out_len, |_, _| {
            Ok(NOT_ACTED.to_string())
        })
    }
}

/// What a local surface naming no node says on every answer.
///
/// # Safety
/// As section 10's exports.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_surface_unnamed_v1(
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is this export's, passed on whole.
    unsafe {
        answer(input, argument, out, cap, out_len, |_, _| {
            Ok(UNNAMED.to_string())
        })
    }
}

// A choice as JSON.
fn decided(choice: &Choice) -> Value {
    let path =
        |named: &Option<PathBuf>| named.as_deref().map(Path::display).map(|at| at.to_string());
    match choice {
        Choice::Snapshot(at) => json!({ "surface": "snapshot", "path": at.display().to_string() }),
        Choice::Local(endpoint) => json!({ "surface": "local", "endpoint": endpoint }),
        Choice::Remote { address, named } => json!({
            "surface": "remote",
            "address": address,
            "certificate": path(&named.certificate),
            "key": path(&named.key),
            "anchors": path(&named.anchors),
            "kept": named.kept,
        }),
    }
}
