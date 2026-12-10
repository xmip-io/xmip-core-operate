//! One publication as the scope tree it is (ADR-0027): every scope with its
//! leaves worst first, its worst, its own record, its rollup, its children
//! worst first, its six figures and the pressure on what a node bounds, all
//! computed in one pass when the publication is read, then answered by
//! lookup. A scope holds its records as their places in the publication,
//! never copies, so a surface across the C ABI is answered by place and
//! keeps the records it read (`ffi::surface::index`). Every counted kind is
//! held beneath a scope as observe rolls it up (`Counted::rollup`): a count
//! summed, a time the longest, room the least.

mod lookup;

pub use lookup::Placed;

use std::collections::{BTreeMap, HashMap};

use observe::{Count, Counted, Health, HealthRecord, Standing};

use crate::surface::node_capability::NodeCapability;
use crate::surface::scope_tree::{self, ROOT};

/// Each counted kind's figure beneath one scope, by its place in
/// `Counted::ALL`.
type Sums = [Option<u64>; Counted::ALL.len()];

/// One scope and what the index knows of it.
#[derive(Clone, Debug)]
struct Entry {
    scope: String,
    label: String,
    parent: Option<usize>,
    stage: &'static str,
    begins_stage: bool,
    /// The records at and beneath it, worst first, by place.
    leaves: Vec<u32>,
    children: Vec<usize>,
    /// The record published at it, the last there, by place.
    own: Option<u32>,
    /// How many records are published at it itself, not beneath it.
    owned: u32,
    sums: Sums,
}

/// A publication's scope tree.
#[derive(Clone, Debug)]
pub struct ScopeIndex {
    records: Vec<HealthRecord>,
    entries: Vec<Entry>,
    at: HashMap<String, usize>,
    stages: HashMap<&'static str, u32>,
    declared: BTreeMap<String, NodeCapability>,
    /// The publication's revision.
    pub revision: u64,
    /// Who published it.
    pub source: String,
    /// When its newest figure was observed.
    pub observed: Option<i64>,
}

impl ScopeIndex {
    /// Nothing published, said by `source`.
    #[must_use]
    pub fn empty(source: &str) -> Self {
        Self::build(Vec::new(), &[], 0, source)
    }

    /// The tree `records` and `counts` make; each record keeps its place.
    #[must_use]
    pub fn build(
        records: Vec<HealthRecord>,
        counts: &[Count],
        revision: u64,
        source: &str,
    ) -> Self {
        let mut index = Self {
            records: Vec::new(),
            entries: vec![Entry {
                scope: ROOT.to_string(),
                label: "cluster".to_string(),
                parent: None,
                stage: "",
                begins_stage: false,
                leaves: Vec::new(),
                children: Vec::new(),
                own: None,
                owned: 0,
                sums: [None; Counted::ALL.len()],
            }],
            at: HashMap::from([(ROOT.to_string(), 0)]),
            stages: HashMap::new(),
            declared: BTreeMap::new(),
            revision,
            source: source.to_string(),
            observed: None,
        };

        for record in &records {
            if let Some(said) = NodeCapability::declared(&record.scope, &record.evidence) {
                index.declared.insert(said.node.clone(), said);
            }
        }

        let standing: Vec<_> = records.iter().map(HealthRecord::standing).collect();
        let order = Standing::worst_first(&standing);
        drop(standing);

        for at in order {
            index.hold(&records[at].scope, place(at));
        }
        index.records = records;

        for count in counts {
            index.count(count);
        }

        index.order();
        index
    }

    fn hold(&mut self, scope: &str, at: u32) {
        self.entries[0].leaves.push(at);
        let mut entry = 0;

        for reached in self.ancestry(scope) {
            self.entries[reached].leaves.push(at);
            entry = reached;
        }

        let owner = &mut self.entries[entry];
        owner.owned += 1;
        if owner.own.is_none_or(|before| at > before) {
            owner.own = Some(at);
        }

        let stage = owner.stage;
        if !stage.is_empty() {
            self.stages.entry(stage).or_insert(at);
        }
    }

    fn count(&mut self, count: &Count) {
        let (kind, rollup) = (count.counted as usize, count.counted.rollup());
        let add = |sum: &mut Option<u64>| {
            *sum = Some(sum.map_or(count.value, |sum| rollup.with(sum, count.value)));
        };

        add(&mut self.entries[0].sums[kind]);
        for reached in self.ancestry(&count.scope) {
            add(&mut self.entries[reached].sums[kind]);
        }

        self.observed = self.observed.max(Some(count.observed_unix_nanos));
    }

    // The entry of each scope from the cluster down to `scope`, made where
    // none is.
    fn ancestry(&mut self, scope: &str) -> Vec<usize> {
        let parts = scope_tree::parts(scope);
        let mut reached = Vec::with_capacity(parts.len());
        let mut above = 0;

        for depth in 0..parts.len() {
            let joined = scope_tree::join(&parts[..=depth]);
            let entry = if let Some(&entry) = self.at.get(&joined) {
                entry
            } else {
                let stage = scope_tree::stage(&joined);
                let entry = self.entries.len();
                self.entries.push(Entry {
                    // A kind by its title, a name decoded
                    // (`node::artifact::label`).
                    label: node::artifact::label(&joined).into_owned(),
                    scope: joined.clone(),
                    parent: Some(above),
                    stage,
                    begins_stage: !stage.is_empty() && self.entries[above].stage.is_empty(),
                    leaves: Vec::new(),
                    children: Vec::new(),
                    own: None,
                    owned: 0,
                    sums: [None; Counted::ALL.len()],
                });
                self.entries[above].children.push(entry);
                self.at.insert(joined, entry);
                entry
            };
            reached.push(entry);
            above = entry;
        }

        reached
    }

    // Every parent's children worst first, told apart by label.
    fn order(&mut self) {
        for parent in 0..self.entries.len() {
            if self.entries[parent].children.len() < 2 {
                continue;
            }
            // Taken while ordered: how a child stands reads its own leaves and
            // label, never its parent's children.
            let children = std::mem::take(&mut self.entries[parent].children);
            let ordered =
                scope_tree::worst_first_by(&children, |&child| self.standing(&self.entries[child]));
            self.entries[parent].children = ordered;
        }
    }

    fn worst_of(&self, entry: &Entry) -> Option<&HealthRecord> {
        entry.leaves.first().map(|&at| &self.records[at as usize])
    }

    fn mood_of(&self, entry: &Entry) -> Option<Health> {
        let worst = self.worst_of(entry)?.health;
        Some(if entry.children.is_empty() {
            worst
        } else {
            scope_tree::rolled(worst)
        })
    }

    fn standing(&self, entry: &Entry) -> HealthRecord {
        let (health, severity) = self
            .worst_of(entry)
            .map_or((Health::Fine, 0), |worst| (worst.health, worst.severity));
        scope_tree::standing(&entry.label, health, severity)
    }

    fn entry(&self, scope: &str) -> Option<&Entry> {
        if scope == ROOT {
            return self.entries.first();
        }
        // A scope spelled as the tree spells it is found as it is; only
        // another spelling is joined anew.
        let at = match self.at.get(scope) {
            Some(&at) => at,
            None => *self.at.get(&scope_tree::join(&scope_tree::parts(scope)))?,
        };
        Some(&self.entries[at])
    }
}

// A record's place, as the C ABI carries it.
fn place(at: usize) -> u32 {
    u32::try_from(at).unwrap_or(u32::MAX)
}

#[cfg(test)]
mod tests {
    use super::*;

    fn count(scope: &str, counted: Counted, value: u64) -> Count {
        Count {
            scope: scope.to_string(),
            counted,
            value,
            window_start_unix_nanos: 5,
            window_end_unix_nanos: 5,
            observed_unix_nanos: 5,
        }
    }

    #[test]
    fn the_pressure_rolls_up_as_observe_says_beside_the_six_summed() {
        let node = configure::fixture::test_cluster().node_scope(0);
        let send = format!("{node}/pressure/send-pool");
        let work = format!("{node}/pressure/work-pool");
        let storage = format!("{node}/storage");
        let counts = [
            count(&send, Counted::Threads, 40),
            count(&work, Counted::Threads, 2),
            count(&send, Counted::Waited, 900),
            count(&work, Counted::Waited, 61_000),
            count(&storage, Counted::Room, 7_000),
            count(&format!("{node}/ReceiveLocation/in"), Counted::Streams, 3),
        ];
        let mood = HealthRecord {
            scope: send.clone(),
            health: Health::Stressed,
            severity: 83,
            evidence: "holds 40 of 48 threads".to_string(),
            observed_unix_nanos: 5,
        };
        let index = ScopeIndex::build(vec![mood], &counts, 1, "a test");

        let pressed = index.pressure(&node);
        assert_eq!(pressed.of(Counted::Threads), Some(42), "added up");
        assert_eq!(pressed.of(Counted::Waited), Some(61_000), "the longest");
        assert_eq!(pressed.of(Counted::Room), Some(7_000));
        assert_eq!(pressed.of(Counted::Waiting), None, "never published");
        assert_eq!(
            index.measure(&send, Counted::Waited, 0).map(|at| at.value),
            Some(900)
        );
        assert_eq!(index.figures(&node).of(Counted::Streams), Some(3));
        assert!(!index.figures(&storage).has_values(), "a level is no count");
        assert_eq!(
            index.own(&send).map(|own| own.health),
            Some(Health::Stressed)
        );
        assert!(
            !index
                .pressure(&format!("{node}/ReceiveLocation"))
                .has_values()
        );
    }

    /// ADR-0027, amendment 2026-12-09: a kind reads by its title and a name
    /// decoded, a stage begins at each kind beneath its node, and what a
    /// stage configures is listed wherever its Port puts it.
    #[test]
    fn kinds_read_by_title_names_decoded_and_a_stage_lists_what_it_configures() {
        use node::artifact::{self, ArtifactKind};
        let node = configure::fixture::test_cluster().node_scope(0);
        let port = artifact::beneath(&node, ArtifactKind::ReceivePort, "Orders");
        let ported = artifact::beneath(&port, ArtifactKind::ReceiveLocation, "Orders in");
        let alone = artifact::beneath(&node, ArtifactKind::ReceiveLocation, "Returns");
        let records = [&ported, &alone].map(|scope| HealthRecord {
            scope: scope.clone(),
            health: Health::Fine,
            severity: 0,
            evidence: String::new(),
            observed_unix_nanos: 5,
        });
        let index = ScopeIndex::build(records.to_vec(), &[], 1, "a test");

        assert_eq!(index.label_borrowed(&port), "Orders");
        assert_eq!(index.label_borrowed(&ported), "Orders in");
        assert_eq!(
            index.label_borrowed(&format!("{node}/ReceivePort")),
            "Receive Port"
        );
        // On a node in the order the stage holds its kinds, never by name.
        assert_eq!(
            index.stage_scopes_borrowed("receive"),
            [
                format!("{node}/ReceivePort"),
                format!("{node}/ReceiveLocation")
            ]
        );
        let mut configured = vec![alone.as_str(), ported.as_str()];
        configured.sort_unstable();
        assert_eq!(index.configured_borrowed("receive"), configured);
        assert!(
            index.configured_borrowed("nothing").is_empty(),
            "a kind nothing configures names nothing"
        );
    }
}
