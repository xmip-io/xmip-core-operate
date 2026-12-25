//! Integration design operations. The transport envelope is JSON. The
//! environment, package, bindings and site values are all TOML documents.

use configure::dependency::package;
use serde::Deserialize;

use crate::Refusal;

#[derive(Deserialize)]
#[serde(tag = "action", rename_all = "lowercase", deny_unknown_fields)]
enum Request {
    List,
    Preprocess {
        values: String,
    },
    Export {
        name: String,
    },
    Bindings {
        package: String,
    },
    Import {
        package: String,
        bindings: Option<String>,
        values: Option<String>,
    },
}

/// Return the proposed file contents to the caller. Never open a file from
/// the argument, change the input environment or activate a design.
///
/// # Errors
/// A malformed request or a refusal from the package or dependency checks.
pub fn transfer(cluster: &str, argument: &str) -> Result<String, Refusal> {
    let request = serde_json::from_str(argument)
        .map_err(|_error| Refusal::Invalid("Invalid Integration request".into()))?;
    match request {
        Request::Preprocess { values } => package::preprocess(cluster, &values),
        Request::List => {
            let designs = configure::applications(cluster).map_err(Refusal::Invalid)?;
            return super::json(&designs.iter().map(|one| &one.name).collect::<Vec<_>>());
        }
        Request::Export { name } => package::export(cluster, &name),
        Request::Bindings { package } => package::bindings(cluster, &package),
        Request::Import {
            package,
            bindings,
            values,
        } => match (bindings, values) {
            (None, None) => package::import(cluster, &package),
            (Some(profile), None) => package::import_with_bindings(cluster, &package, &profile),
            (Some(profile), Some(site)) => {
                package::import_with_variables(cluster, &package, &profile, &site)
            }
            (None, Some(_)) => Err("Site values require a binding profile".into()),
        },
    }
    .map_err(Refusal::Invalid)
}
