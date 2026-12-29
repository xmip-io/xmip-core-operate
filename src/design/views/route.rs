//! The Route view: every Xmip Application the file holds as a section, its
//! routes drawn, and every binding.

use super::{Container, Entry, Place, entry};
use crate::design::field::beneath;
use crate::design::kinds::{Holder, ROUTE};
use crate::design::routes::{RouteNode, Routes};
use configure::section::{ApplicationSection, SECTIONS};
use route::Subscription;
use toml::Value;

pub(super) type Answer = (Option<&'static str>, Vec<Entry>, Vec<Place>);

/// Every Xmip Application held as a section, its routes drawn, and every
/// binding.
pub(super) fn routes(containers: &[Container<'_>]) -> Answer {
    let mut entries = Vec::new();
    let mut places = vec![Place {
        section: vec![SECTIONS.into()],
        scope: "cluster".to_string(),
    }];
    for container in containers {
        let Some(own) = container.table else { continue };
        match container.holder {
            Holder::Application => {
                let section = ApplicationSection(own.clone());
                let mut drawn = entry(container.section.clone(), section.name(), "", own);
                drawn.scope = "Xmip Application".to_string();
                match section.application() {
                    Ok(document) => drawn.routes = Some(Routes::of(&document)),
                    Err(error) => {
                        drawn.routes = unfinished(&section);
                        drawn.problems.push(error);
                    }
                }
                entries.push(drawn);
            }
            Holder::Binding => {
                let name = container.section.last().map_or("", String::as_str);
                entries.push(entry(
                    container.section.clone(),
                    name,
                    &container.scope,
                    own,
                ));
            }
            Holder::Node => places.push(Place {
                section: beneath(&container.section, &["applications"]),
                scope: container.scope.clone(),
            }),
        }
    }
    (Some(ROUTE), entries, places)
}

/// The routes of a section that only its Subscriptions keep from reading as
/// an Application: each that is not finished is drawn with what it holds, so
/// that it takes nothing from the others.
fn unfinished(section: &ApplicationSection) -> Option<Routes> {
    let mut own = section.0.clone();
    let written = own.get_mut("subscriptions")?.as_array_mut()?;
    let reads = |one: &Value| one.clone().try_into::<Subscription>().is_ok();
    let (whole, open): (Vec<Value>, Vec<Value>) = written.drain(..).partition(reads);
    *written = whole;
    let mut routes = Routes::of(&ApplicationSection(own).application().ok()?);
    let text = |one: &Value, key: &str| one.get(key)?.as_str().map(str::to_string);
    routes.nodes.extend(open.iter().filter_map(|one| {
        let filter = text(one, "filter");
        Some(RouteNode::unfinished(&text(one, "id")?, filter.as_deref()))
    }));
    Some(routes)
}
