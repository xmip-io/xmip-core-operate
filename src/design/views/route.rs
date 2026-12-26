//! The Route view: every Xmip Application the file holds as a section, its
//! routes drawn, and every binding.

use super::{Container, Entry, Place, entry};
use crate::design::field::beneath;
use crate::design::kinds::{Holder, ROUTE};
use crate::design::routes::Routes;
use configure::section::{ApplicationSection, SECTIONS};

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
                    Err(error) => drawn.problems.push(error),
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
