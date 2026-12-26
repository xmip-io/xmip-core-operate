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
/// A malformed request or a refusal from the package or dependency checks, a
/// setting no carried declaration covers among them.
pub fn transfer(cluster: &str, argument: &str) -> Result<String, Refusal> {
    crate::catalogue::carried();
    let declared = &runtime::catalogue::declarations();
    let request = serde_json::from_str(argument)
        .map_err(|_error| Refusal::Invalid("Invalid Integration request".into()))?;
    match request {
        Request::Preprocess { values } => package::preprocess(cluster, &values, declared),
        Request::List => {
            let designs = configure::applications(cluster).map_err(Refusal::Invalid)?;
            return super::json(&designs.iter().map(|one| &one.name).collect::<Vec<_>>());
        }
        Request::Export { name } => package::export(cluster, &name, declared),
        Request::Bindings { package } => package::bindings(cluster, &package, declared),
        Request::Import {
            package,
            bindings,
            values,
        } => match (bindings, values) {
            (None, None) => package::import(cluster, &package, declared),
            (Some(profile), None) => {
                package::import_with_bindings(cluster, &package, &profile, declared)
            }
            (Some(profile), Some(site)) => {
                package::import_with_variables(cluster, &package, &profile, &site, declared)
            }
            (None, Some(_)) => Err("Site values require a binding profile".into()),
        },
    }
    .map_err(Refusal::Invalid)
}

#[cfg(test)]
mod tests {
    use super::*;

    const SITE: &str = "
[[xmip_applications]]
name = 'Dispatch'
[[xmip_applications.send_ports]]
name = 'Deliver'
[[applications]]
name = 'Dispatch'
[[applications.send_ports]]
name = 'Deliver'
node = 'TX'
address = 'kafka://broker.example:9092'
settings = { topic = 'orders' }
";

    fn bindings(site: &str) -> Result<String, Refusal> {
        let ask = |request: serde_json::Value| transfer(site, &request.to_string());
        let package = ask(serde_json::json!({"action": "export", "name": "Dispatch"}))?;
        ask(serde_json::json!({"action": "bindings", "package": package}))
    }

    #[test]
    fn settings_travel_by_the_declarations_this_library_carries() {
        let profile = bindings(SITE).expect("kafka declares topic");
        assert!(profile.contains("orders"), "{profile}");
        let unsafe_site = SITE.replace("topic =", "connection_string = 'hunter2', topic =");
        let Err(Refusal::Invalid(why)) = bindings(&unsafe_site) else {
            panic!("a setting kafka does not declare is refused");
        };
        assert!(
            why.contains("connection_string") && why.contains("kafka"),
            "{why}"
        );
        assert!(!why.contains("hunter2"), "{why}");
    }
}
