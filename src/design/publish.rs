//! A cluster's design given to its nodes: every node's slice, signed by the
//! cluster's authority, written where each node's is taken from. All of them
//! or none: nothing is written while the runtime finds a problem
//! ([`crate::design::check`]), nor before every slice is signed.

use std::path::{Component, Path, PathBuf};

use provision::issuer::CERTIFICATE;
use runtime::plane::grant::Grants;
use runtime::plane::role::Role;
use runtime::signed::{AUTHORITY, sliced_signed};

use crate::Refusal;
use crate::design::{NOT_A_CLUSTER, check};

/// A node's own document in its folder.
const SLICE: &str = "node.xmip";

/// Where a design is published, and who may.
#[derive(Clone, Copy, Debug)]
pub struct Target<'t> {
    /// Holds a folder for each node.
    pub directory: &'t Path,
    /// The folder of the authority that signs; none for this account's own.
    pub authority: Option<&'t Path>,
    /// Whether the authority is placed beside a slice where none is there,
    /// as an isolated session's is, or must be there already.
    pub places_authority: bool,
}

/// The account of this process may publish to the cluster `name`: a
/// Developer of it, or whoever runs an isolated session.
///
/// # Errors
/// It may not, in words.
pub fn allowed(name: &str) -> Result<(), String> {
    if Grants::isolated() {
        return Ok(());
    }
    Grants::require_account(name, Role::Developer)
}

/// Write every node's signed slice of the cluster's file `cluster` to
/// `target`, asking `allowed` of the cluster's name first and again as each
/// file takes its place; the nodes written.
///
/// # Errors
/// A node's own document; a problem left in the design; a caller not
/// allowed; an authority the target does not hold; or a file that cannot be
/// written.
pub fn publish(
    cluster: &str,
    target: &Target<'_>,
    allowed: impl Fn(&str) -> Result<(), String>,
) -> Result<Vec<String>, Refusal> {
    if configure::document_kind(cluster) == configure::DocumentKind::Node {
        return Err(Refusal::Invalid(NOT_A_CLUSTER.to_string()));
    }
    if !target.directory.is_absolute() {
        return Err(Refusal::Invalid(format!(
            "'{}' is no full path: a design is published to a folder named whole",
            target.directory.display()
        )));
    }
    let left = check::problems(cluster);
    if let Some(first) = left.first() {
        let count = left.len();
        let problems = if count == 1 {
            "problem is"
        } else {
            "problems are"
        };
        return Err(Refusal::Invalid(format!(
            "{count} {problems} left in the design: {}",
            first.said
        )));
    }
    let name = configure::cluster::cluster_name(cluster)?.unwrap_or_default();
    allowed(&name).map_err(Refusal::Auth)?;

    let mut signed = Vec::new();
    for (node, _) in configure::slices(cluster)? {
        let folder = target.directory.join(folder(&node)?);
        let (slice, place) = sliced_signed(cluster, &node, None, target.authority)?;
        let kept = place.join(CERTIFICATE);
        let authority = read(&kept)?;
        let beside = folder.join(AUTHORITY).join(CERTIFICATE);
        if !target.places_authority && read(&beside).ok().as_ref() != Some(&authority) {
            return Err(Refusal::State(format!(
                "{} does not hold this cluster's authority; an Administrator places it there \
                 before the first design is published",
                beside.display()
            )));
        }
        signed.push((node, folder, beside, slice, authority));
    }
    let mut nodes = Vec::with_capacity(signed.len());
    for (node, folder, beside, slice, authority) in signed {
        if target.places_authority {
            keep(&beside, &authority, || allowed(&name).is_ok())?;
        }
        keep(&folder.join(SLICE), &slice, || allowed(&name).is_ok())?;
        nodes.push(node);
    }
    Ok(nodes)
}

/// The folder of `node`, one beneath the target and never beside it.
fn folder(node: &str) -> Result<PathBuf, Refusal> {
    let path = Path::new(node);
    let mut parts = path.components();
    let one = matches!(
        (parts.next(), parts.next()),
        (Some(Component::Normal(_)), None)
    );
    if !one || node.contains(['/', '\\', ':']) {
        return Err(Refusal::Invalid(format!(
            "the node's name '{node}' is no folder's, so its slice has no place"
        )));
    }
    Ok(path.to_path_buf())
}

fn read(path: &Path) -> Result<String, Refusal> {
    std::fs::read_to_string(path)
        .map_err(|error| Refusal::io(format_args!("the authority at {}", path.display()), error))
}

fn keep(path: &Path, text: &str, allowed: impl FnOnce() -> bool) -> Result<(), Refusal> {
    if let Some(folder) = path.parent() {
        std::fs::create_dir_all(folder).map_err(|error| Refusal::io(folder.display(), error))?;
    }
    let at = path
        .to_str()
        .ok_or_else(|| Refusal::Invalid(format!("{} is not UTF-8", path.display())))?;
    crate::document::keep(at, text.as_bytes(), allowed)
}

#[cfg(test)]
mod tests;
