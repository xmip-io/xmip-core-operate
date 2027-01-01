//! `xmip_operate.h` section 10: `cluster.xmip` read, edited and
//! sliced for the designer and the Operation Desktop (ADR-0064, amendment
//! 2026-10-03; ADR-0031, amendment 2026-10-05), what the exports do.
//! The exports are `ffi/design.rs`'s; each reads its text, calls this, and
//! writes back what it answers, as JSON — in memory, never to disk
//! (ADR-0031 clause 2).
//!
//! The designer's view of a Xmip Application — its [`routes`], a filter's
//! structure ([`filter`]) and the edits it makes ([`mod@edit`]) — and of the
//! cluster's one `cluster.xmip`, artifact by artifact ([`mod@views`]), and the
//! edits it makes there ([`view_edit`]) are below; so is what an editor
//! suggests, looks up and renames by (ADR-0064, amendment 2026-10-13): the
//! keys each table may hold, read from configure's types ([`keys`],
//! [`shape`]), where each table and key is written ([`written`]), and what
//! names what ([`references`]). What a document means, its reading, binding
//! and slicing, is `xmip-core-configure`'s, and nothing here restates it
//! (ADR-0064, amendment 2026-11-16).

pub mod check;
mod draft;
pub mod edit;
mod element;
mod entry;
pub mod field;
pub mod filter;
pub mod identity;
pub mod integration;
pub mod keys;
mod kinds;
pub mod offered;
mod probe;
pub mod publish;
mod reference_edit;
pub mod references;
pub mod routes;
pub mod running;
pub mod shape;
pub mod view_edit;
pub mod views;
pub mod written;

use configure::{DocumentKind, document_kind};
use serde::Serialize;

use crate::Refusal;
use filter::FilterPart;
use runtime::tuning::TUNING;
use view_edit::{ClusterEdit, apply};
use views::Views;

/// Why a node's own document is not sliced: it is the slice.
pub const NOT_A_CLUSTER: &str = "this is a node's configuration document, not a cluster's \
                                 cluster.xmip: it declares no [nodes]; only the cluster's file is \
                                 edited, and each node's is sliced from it";

/// The declared name of a cluster TOML document during folder discovery.
/// Skip snapshots, node slices and unnamed documents without building the
/// designer's full set of artifact views for each candidate.
#[must_use]
pub fn environment_name(text: &str) -> Option<String> {
    if document_kind(text) != DocumentKind::Cluster {
        return None;
    }
    configure::cluster::cluster_name(text)
        .ok()
        .flatten()
        .filter(|name| !name.trim().is_empty())
}

/// The cluster's file as one view per artifact kind, [`Views::of`], with
/// `document`: `cluster` where the text declares its nodes and `node` where
/// it is a node's own document, [`document_kind`] — so a surface offers no
/// node's file for editing without a rule of its own (ADR-0031, amendment
/// 2026-10-05).
///
/// # Errors
/// The reader's words when the text is not TOML.
pub fn views(cluster: &str) -> Result<String, Refusal> {
    let mut answer = value(&Views::of(cluster)?.offering(Some(TUNING), &node::NodeRole::WORDS))?;
    answer["document"] = match document_kind(cluster) {
        DocumentKind::Cluster => "cluster",
        DocumentKind::Node => "node",
    }
    .into();
    // `[tuning]`'s keys are the runtime's own declaration (`tuning.rs`), so
    // an editor suggests and explains them as it does a Location's settings.
    answer["tuning"] = value(&TUNING)?;
    json(&answer)
}

/// Each node's configuration document sliced from the cluster's file by
/// the one slicing, [`configure::slices`] — or the one node `node` names,
/// [`configure::slice`] — as `{"slices":[{"node","text"}]}`: what a surface
/// writes and ships to each node when the cluster's file is saved (ADR-0031,
/// amendment 2026-10-05).
///
/// # Errors
/// A node's own document, which is never sliced; or the slicing's words:
/// the text is not TOML, declares no such node, or a node does not slice.
pub fn slices(cluster: &str, node: &str) -> Result<String, Refusal> {
    if document_kind(cluster) == DocumentKind::Node {
        return Err(Refusal::Invalid(NOT_A_CLUSTER.to_string()));
    }
    let cut = if node.is_empty() {
        configure::slices(cluster)?
    } else {
        vec![(node.to_string(), configure::slice(cluster, node)?)]
    };
    let answered: Vec<serde_json::Value> = cut
        .into_iter()
        .map(|(node, text)| serde_json::json!({ "node": node, "text": text }))
        .collect();
    json(&serde_json::json!({ "slices": answered }))
}

/// `node`'s document sliced from the cluster's file `cluster` and signed by
/// the cluster's authority, the runtime's one slicing and signing
/// (`signed::sliced_signed`; ADR-0031, amendments 2026-11-06, 2026-11-19
/// and 2026-11-25). `argument` is `{"node"}`, and where given `"name"`, the
/// cluster's name the environment gives, and `"authority"`, the folder the
/// authority is kept in, which signs in place of this account's own on this
/// machine (`signed::own_authority`), never one beside the cluster's file;
/// made there where none is kept; the answer is `{"text","authority"}`, the
/// file the node is given and the certificate it checks it by, which a
/// surface writes beside it.
///
/// # Errors
/// As [`slices`]; an argument that is not those; the cluster has no name
/// and no folder is named; or the authority cannot be kept.
pub fn signed_slice(cluster: &str, argument: &str) -> Result<String, Refusal> {
    #[derive(serde::Deserialize)]
    struct Asked {
        node: String,
        name: Option<String>,
        authority: Option<String>,
    }
    let asked: Asked = serde_json::from_str(argument).map_err(|error| {
        Refusal::Malformed(format!("the argument is not {{\"node\"}}: {error}"))
    })?;
    if document_kind(cluster) == DocumentKind::Node {
        return Err(Refusal::Invalid(NOT_A_CLUSTER.to_string()));
    }
    let kept = asked.authority.as_deref().map(std::path::Path::new);
    let (text, place) =
        runtime::signed::sliced_signed(cluster, &asked.node, asked.name.as_deref(), kept)?;
    let authority =
        std::fs::read_to_string(place.join(provision::issuer::CERTIFICATE)).map_err(|error| {
            Refusal::io(
                format_args!("the cluster's authority at {}", place.display()),
                error,
            )
        })?;
    json(&serde_json::json!({ "text": text, "authority": authority }))
}

/// What stands between the cluster's file and its publication, as
/// `{"problems":[{"said","nodes","section","key","at"}]}`
/// ([`check::problems`]).
///
/// # Errors
/// None of the file's: what is wrong with it is the answer.
pub fn checked(cluster: &str) -> Result<String, Refusal> {
    json(&serde_json::json!({ "problems": check::problems(cluster) }))
}

/// Where the work of the cluster's file runs, as `{"nodes":[{"node","roles",
/// "band","column"}],"work":[{"section","nodes"}],"refused":[{"said",
/// "sections"}],"unfit":[…],"bound"}` ([`running::runs`]).
///
/// # Errors
/// The text is not TOML.
pub fn run_where(cluster: &str) -> Result<String, Refusal> {
    json(&running::runs(cluster)?)
}

/// The cluster's file published to the folder `argument` names,
/// `{"directory"}`, and where given `"authority"`, the folder the authority
/// that signs is kept in; the answer is `{"nodes"}`, those given their slice
/// ([`publish::publish`]).
///
/// # Errors
/// As [`publish::publish`]; an argument that is not those.
pub fn published(cluster: &str, argument: &str) -> Result<String, Refusal> {
    #[derive(serde::Deserialize)]
    struct Asked {
        directory: String,
        authority: Option<String>,
    }
    let asked: Asked = serde_json::from_str(argument).map_err(|error| {
        Refusal::Malformed(format!("the argument is not {{\"directory\"}}: {error}"))
    })?;
    let target = publish::Target {
        directory: std::path::Path::new(&asked.directory),
        authority: asked.authority.as_deref().map(std::path::Path::new),
        places_authority: runtime::plane::grant::Grants::isolated(),
    };
    let nodes = publish::publish(cluster, &target, publish::allowed)?;
    json(&serde_json::json!({ "nodes": nodes }))
}

/// A filter's text as rows and groups, [`filter::structure`].
///
/// # Errors
/// The expression language's words when the text does not compile.
pub fn filter_structure(text: &str) -> Result<String, Refusal> {
    json(&filter::structure(text)?)
}

/// Rows and groups as the filter's canonical text, [`filter::text`].
///
/// # Errors
/// When the JSON is not a filter's structure, or a row does not read.
pub fn filter_text(structure: &str) -> Result<String, Refusal> {
    let part: FilterPart = serde_json::from_str(structure)
        .map_err(|error| Refusal::Malformed(format!("not a filter's rows and groups: {error}")))?;
    filter::text(&part)
}

/// The cluster's file with an edit made to it, [`apply`].
///
/// # Errors
/// When the JSON is not an edit, or configure refuses it.
pub fn edit(cluster: &str, edit: &str) -> Result<String, Refusal> {
    if let Ok(draft::Design { design }) = serde_json::from_str(edit) {
        return view_edit::design(cluster, &design);
    }
    let edit: ClusterEdit = serde_json::from_str(edit)
        .map_err(|error| Refusal::Malformed(format!("not an edit: {error}")))?;
    apply(cluster, &edit)
}

// An answer of the designer's own types as JSON: serde failing to write one
// is never the caller's doing.
fn json(answer: &impl Serialize) -> Result<String, Refusal> {
    serde_json::to_string(answer).map_err(|error| Refusal::Internal(error.to_string()))
}

// The same, as a value an answer is built on.
fn value(answer: &impl Serialize) -> Result<serde_json::Value, Refusal> {
    serde_json::to_value(answer).map_err(|error| Refusal::Internal(error.to_string()))
}

#[cfg(test)]
mod tests {
    use std::assert_matches;

    use super::*;

    /// A cluster holding one Xmip Application as a section; no node is
    /// named, so no name is written here.
    const CLUSTER: &str = "[service]\nname = \"xmip\"\n\n[[xmip_applications]]\n\
                           name = \"Orders\"\n\n[[xmip_applications.send_ports]]\n\
                           name = \"Billing\"\n\n[[xmip_applications.subscriptions]]\n\
                           id = \"billing\"\ndestination = { send-port = \"Billing\" }\n\
                           filter = \"true\"\n";

    #[test]
    fn the_views_cross_as_configure_answers_them() {
        let answer: serde_json::Value =
            serde_json::from_str(&views(CLUSTER).expect("views")).expect("JSON");

        assert_eq!(answer["views"][0]["kind"], "cluster");
        assert_eq!(answer["document"], "node");
        // Found by its kind, never by its place: a view added before it
        // (the Parties, 2026-10-13) must not move what this test reads.
        let route = answer["views"]
            .as_array()
            .expect("views")
            .iter()
            .find(|view| view["kind"] == "route")
            .expect("the route view");
        assert_eq!(route["entries"][0]["routes"]["application"], "Orders");
        assert_eq!(
            route["entries"][0]["routes"]["edges"][0]["to"],
            "send-port:Billing"
        );
        let tuning = answer["tuning"]["settings"].as_array().expect("declared");
        assert!(tuning.iter().any(|setting| setting["name"] == "segments"));
        assert_eq!(answer["references"][0]["names"], "Work Process");
        assert!(
            answer["keys"]
                .as_array()
                .is_some_and(|keys| !keys.is_empty())
        );
        assert_matches!(views("not = [toml"), Err(Refusal::Malformed(_)));
    }

    #[test]
    fn a_filter_crosses_to_its_structure_and_back_to_the_same_text() {
        let text = "message.Urgent.is_some() || !(message.Amount < 10)";
        let structure = filter_structure(text).expect("structure");

        assert_eq!(filter_text(&structure).expect("text"), text);
        assert_matches!(filter_text("{}"), Err(Refusal::Malformed(_)));
        assert_matches!(filter_structure("message.Amount = 1"), Err(_));
    }

    #[test]
    fn an_edit_crosses_as_json_and_comes_back_as_the_text() {
        let edited = edit(
            CLUSTER,
            &serde_json::json!({ "application": {
                "application": "Orders", "edit": { "add-send-port": { "name": "Ledger" } } } })
            .to_string(),
        )
        .expect("edits");

        assert!(edited.contains("name = \"Ledger\""), "{edited}");
        assert_matches!(
            edit(CLUSTER, r#"{"remove-everything":{}}"#),
            Err(Refusal::Malformed(_))
        );
    }

    #[test]
    fn the_slices_cross_as_the_one_slicing_writes_them() {
        let test = configure::fixture::test_cluster();
        let [one, two] = [0, 1].map(|place| test.node(place).name.clone());
        let cluster = format!("{CLUSTER}\n[nodes.{one}]\n\n[nodes.{two}]\n");
        let every: serde_json::Value =
            serde_json::from_str(&slices(&cluster, "").expect("slices")).expect("JSON");

        assert_eq!(every["slices"].as_array().map(Vec::len), Some(2));
        assert_eq!(every["slices"][0]["node"], one.as_str());
        assert_eq!(
            every["slices"][0]["text"],
            configure::slice(&cluster, &one).expect("slice")
        );

        let only: serde_json::Value =
            serde_json::from_str(&slices(&cluster, &two).expect("slice")).expect("JSON");
        assert_eq!(only["slices"][0]["node"], two.as_str());
        assert_matches!(slices(&cluster, &format!("{one}{two}")), Err(_));
        assert_matches!(
            slices(&format!("[service]\nnode_name = \"{one}\"\n"), ""),
            Err(Refusal::Invalid(said)) if said == NOT_A_CLUSTER
        );
    }

    #[test]
    fn a_signed_slice_takes_the_cluster_and_authority_its_argument_names() {
        let own = file::temporary::Folder::new("operate-signed-slice");
        let kept = own.join("kept");
        let authority = provision::Issuer::kept_or_made(&kept, "kept authority", 0, 3_153_600_000)
            .expect("an authority");
        let test = configure::fixture::test_cluster();
        let node = test.node(0).name.clone();
        let cluster = format!("{CLUSTER}\n[nodes.{node}]\n");
        let argument = serde_json::json!({
            "node": node,
            "name": test.name,
            "authority": kept.display().to_string(),
        })
        .to_string();

        let answer: serde_json::Value =
            serde_json::from_str(&signed_slice(&cluster, &argument).expect("signed"))
                .expect("JSON");
        let slice = answer["text"].as_str().expect("the slice");
        let named = format!("cluster_name = \"{}\"", test.name);
        assert!(slice.contains(&named), "{slice}");
        assert_eq!(answer["authority"], authority.certificate());
        assert_matches!(
            std::fs::exists(own.join(runtime::signed::AUTHORITY)),
            Ok(false),
            "no authority made beside the file"
        );
    }
}
