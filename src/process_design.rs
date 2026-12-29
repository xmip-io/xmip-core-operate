//! `xmip_operate.h` section 31: a Work Process design viewed, edited,
//! checked and compiled, the arguments a surface hands as JSON read and the
//! answers written, and nothing else. What each does is the runtime's
//! (`runtime::process_design`), through the design format the argument
//! names; none is named here.

use std::path::{Path, PathBuf};

use runtime::process_design::{self as design, FIRST_VERSION, Format, Named};
use serde::Deserialize;
use serde::de::DeserializeOwned;
use serde_json::{Map, Value, json};

use crate::Refusal;
use crate::ffi::text::json_of;

const UNREAD: &str = "not what a Work Process design is asked with: ";

/// What reads a design: every argument's `format` and `path`.
#[derive(Default, Deserialize)]
#[serde(default, deny_unknown_fields)]
struct Reads {
    format: Option<String>,
    path: Option<PathBuf>,
}

#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct Edits {
    format: Option<String>,
    path: Option<PathBuf>,
    edit: Map<String, Value>,
}

#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct Compiles {
    format: Option<String>,
    path: Option<PathBuf>,
    design: String,
    module: String,
    #[serde(default = "first_version")]
    version: (u32, u32, u32),
}

const fn first_version() -> (u32, u32, u32) {
    FIRST_VERSION
}

const fn format<'a>(named: Option<&'a str>, path: Option<&'a Path>) -> Format<'a> {
    Format { named, path }
}

/// `argument`, a JSON object and nothing else: a list would read as the same
/// shape by its order.
fn read<T: DeserializeOwned>(argument: &str) -> Result<T, Refusal> {
    let object: Map<String, Value> = json_of(argument, UNREAD)?;
    serde_json::from_value(Value::Object(object))
        .map_err(|unread| Refusal::Malformed(format!("{UNREAD}{unread}")))
}

/// An argument whose every key is optional, so none may be given.
fn reads(argument: &str) -> Result<Reads, Refusal> {
    if argument.is_empty() {
        return Ok(Reads::default());
    }
    read(argument)
}

/// The design as its format draws it.
pub(crate) fn view(text: &str, argument: &str) -> Result<String, Refusal> {
    let asked = reads(argument)?;
    design::view(text, format(asked.format.as_deref(), asked.path.as_deref()))
        .map_err(Refusal::Invalid)
}

/// The design's text with the argument's one edit made.
pub(crate) fn edit(text: &str, argument: &str) -> Result<String, Refusal> {
    let asked: Edits = read(argument)?;
    let edit = Value::Object(asked.edit).to_string();
    design::edit(
        text,
        &edit,
        format(asked.format.as_deref(), asked.path.as_deref()),
    )
    .map_err(Refusal::Invalid)
}

/// What keeps the design from compiling, `{"problems":[{"at","why"}]}`.
pub(crate) fn check(text: &str, argument: &str) -> Result<String, Refusal> {
    let asked = reads(argument)?;
    let problems = design::check(text, format(asked.format.as_deref(), asked.path.as_deref()))
        .map_err(Refusal::Invalid)?;
    let problems: Vec<Value> = problems
        .into_iter()
        .map(|problem| json!({ "at": problem.at, "why": problem.why }))
        .collect();
    Ok(json!({ "problems": problems }).to_string())
}

/// The unit the design compiles to, `{"crate","files":[{"path","text"}]}`.
pub(crate) fn compile(text: &str, argument: &str) -> Result<String, Refusal> {
    let asked: Compiles = read(argument)?;
    let named = Named {
        design: &asked.design,
        module: &asked.module,
        version: asked.version,
    };
    let unit = design::compile(
        text,
        &named,
        format(asked.format.as_deref(), asked.path.as_deref()),
    )
    .map_err(Refusal::Invalid)?;
    let files = unit
        .files
        .map(|(path, text)| json!({ "path": path, "text": text }));
    Ok(json!({ "crate": unit.folder, "files": files }).to_string())
}
