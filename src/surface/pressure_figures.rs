//! The pressure on what a node bounds at a scope, said beside its six
//! figures by every surface (ADR-0076 clauses 1 and 5): each kind of
//! `observe::Counted::PRESSURE` that was published there, a level rolled up
//! as its kind reads (`observe::Counted::rollup`), in the order observe
//! lists them. What each means is its figure's description, observe's
//! (`english::meaning`). A figure nothing published is `None`, never a
//! zero, and a scope where none was published has none to say.

use observe::Counted;

use crate::surface::OperatorSurface;

/// The pressure figures at `scope` and when the newest was observed.
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct PressureFigures {
    pub scope: String,
    /// Each kind's figure, in `Counted::PRESSURE` order.
    pub values: [Option<u64>; Counted::PRESSURE.len()],
    /// When the newest figure was observed, Unix nanoseconds.
    pub observed: Option<i64>,
}

impl PressureFigures {
    /// Nothing published at `scope`.
    #[must_use]
    pub fn none(scope: &str) -> Self {
        Self {
            scope: scope.to_string(),
            ..Self::default()
        }
    }

    /// The pressure figures `surface` measures at `scope`, kind by kind.
    #[must_use]
    pub fn read(surface: &(impl OperatorSurface + ?Sized), scope: &str) -> Self {
        let mut figures = Self::none(scope);

        for (at, counted) in Counted::PRESSURE.into_iter().enumerate() {
            if let Some(count) = surface.measure(scope, counted) {
                figures.values[at] = Some(count.value);
                figures.observed = figures.observed.max(Some(count.observed_unix_nanos));
            }
        }

        figures
    }

    /// The figure of `counted`; `None` for one not published or no
    /// pressure at all.
    #[must_use]
    pub fn of(&self, counted: Counted) -> Option<u64> {
        Counted::PRESSURE
            .iter()
            .position(|&kind| kind == counted)
            .and_then(|at| self.values[at])
    }

    /// Each figure published, in order, with its kind.
    pub fn published(&self) -> impl Iterator<Item = (Counted, u64)> + '_ {
        Counted::PRESSURE
            .into_iter()
            .zip(self.values)
            .filter_map(|(counted, value)| value.map(|value| (counted, value)))
    }

    /// Whether any figure was published.
    #[must_use]
    pub fn has_values(&self) -> bool {
        self.values.iter().any(Option::is_some)
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn only_what_was_published_is_said_in_observe_s_order() {
        let mut figures = PressureFigures::none("a");
        assert!(!figures.has_values());
        assert_eq!(figures.published().count(), 0);

        figures.values[7] = Some(120);
        figures.values[0] = Some(40);

        assert!(figures.has_values());
        assert_eq!(figures.of(Counted::Threads), Some(40));
        assert_eq!(figures.of(Counted::Waited), Some(120));
        assert_eq!(figures.of(Counted::ThreadsMost), None);
        assert_eq!(figures.of(Counted::Streams), None, "a count is no pressure");
        assert_eq!(
            figures.published().collect::<Vec<_>>(),
            [(Counted::Threads, 40), (Counted::Waited, 120)]
        );
    }
}
