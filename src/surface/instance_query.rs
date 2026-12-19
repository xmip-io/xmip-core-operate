//! What a surface asks of the Work Processes' Instances it lists
//! (`runtime-model.md` section 22; ADR-0066, amendment 2026-11-25), in the
//! words every surface uses: where, `--location` — any step of an
//! Instance's URI (`super::instance_uri`): a cluster, a node, a Port, a
//! Definition or one Instance, and every Instance at or beneath it, the
//! node left out for the same on every node (ADR-0066, amendment
//! 2026-12-09); which kind — a Work Process's, a Receive Location's or a
//! Send Location's; which Definition, by its configured name; one Instance,
//! by its identifier; and the order. Written
//! once: `xmip instances` asks it here, and every .NET surface through section
//! 28's list query (`XMIP_LIST_INSTANCES`).
//!
//! **Newest started first.** The owner, 2026-12-08: *The instances, sorted by
//! id does not help*. A list of Instances opens with the one that started
//! last; each column a person sorts by — the name, its kind and Definition;
//! its state; when it started; how long it ran — orders every Instance
//! listed, across Work Processes and nodes, and the identifier only breaks a
//! tie (ADR-0066, amendment 2026-12-08). A time is greatest first until asked
//! otherwise, a word from the start of the alphabet.

use node::Scope;
use observe::work_process_instance::InstanceKind;
use observe::{WorkProcessInstance, WorkProcessInstances};

use crate::surface::given;
use crate::surface::instance_uri::{InstanceUri, kind_name};
use crate::surface::list_order::{Key, ListOrder};

/// The columns a list of Instances is ordered by, the first its default:
/// when each started, newest first.
pub const COLUMNS: [&str; 4] = ["started", "name", "state", "duration"];

/// What a line asks of the Work Processes' Instances.
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct InstanceQuery {
    pub location: Option<String>,
    /// The kind of Definition, by its word: `work-process`,
    /// `receive-location` or `send-location`; none is every kind.
    pub kind: Option<String>,
    /// The Definition, by its configured name: a Work Process, a Receive
    /// Location or a Send Location.
    pub work_process: Option<String>,
    pub instance: Option<String>,
    /// A column of [`COLUMNS`]; none is `started`.
    pub sort: Option<String>,
    /// `ascending` or `descending`; none is the column's own: greatest first
    /// for a time, ascending for a word.
    pub order: Option<String>,
}

impl InstanceQuery {
    /// The order the query asks.
    ///
    /// # Errors
    ///
    /// A column or an order the list does not take: the REFUSED sentence.
    pub fn order(&self) -> Result<ListOrder, String> {
        self.kind()?;
        let mut asked = ListOrder::asked(self.sort.as_deref(), self.order.as_deref(), &COLUMNS)?;
        if self.order.is_none() {
            asked.descending = greatest_first(&asked.column);
        }
        Ok(asked)
    }

    /// The kind the query asks, if it asks one.
    ///
    /// # Errors
    ///
    /// A word that names no kind: the REFUSED sentence.
    pub fn kind(&self) -> Result<Option<InstanceKind>, String> {
        let Some(word) = self
            .kind
            .as_deref()
            .map(str::trim)
            .filter(|word| !word.is_empty())
        else {
            return Ok(None);
        };
        InstanceKind::named(word).map(Some).ok_or_else(|| {
            let words: Vec<&str> = InstanceKind::ALL.iter().map(|kind| kind.word()).collect();
            format!(
                "REFUSED: '{word}' is no kind of Instance; the kinds are {}.",
                words.join(", ")
            )
        })
    }

    /// Every Instance of `lists` the query selects, as the place of its Work
    /// Process and its own place there, in the order asked, a duration
    /// counted to `now_unix_nanos` where it still runs.
    ///
    /// # Errors
    ///
    /// As [`InstanceQuery::order`].
    pub fn ordered(
        &self,
        lists: &[WorkProcessInstances],
        now_unix_nanos: i64,
    ) -> Result<Vec<(usize, usize)>, String> {
        let order = self.order()?;
        let chosen: Vec<(usize, usize)> = self
            .places(lists)
            .into_iter()
            .flat_map(|(at, places)| places.into_iter().map(move |one| (at, one)))
            .collect();
        let places = order.places(
            &chosen,
            |_| true,
            |&(list, one), column| {
                let list = &lists[list];
                key(list, &list.instances[one], column, now_unix_nanos)
            },
            |&(list, one)| lists[list].instances[one].instance.as_str(),
        );
        Ok(places.into_iter().map(|place| chosen[place]).collect())
    }

    /// The Work Processes of `lists` the query selects, each with only the
    /// Instance it names where it names one, its Instances in the order
    /// asked; one left with none of it is left out.
    ///
    /// # Errors
    ///
    /// As [`InstanceQuery::order`].
    pub fn apply(
        &self,
        lists: &[WorkProcessInstances],
        now_unix_nanos: i64,
    ) -> Result<Vec<WorkProcessInstances>, String> {
        let ordered = self.ordered(lists, now_unix_nanos)?;
        Ok(self
            .places(lists)
            .into_iter()
            .map(|(at, _)| {
                let list = &lists[at];
                WorkProcessInstances {
                    lifecycle: list.lifecycle.clone(),
                    node: list.node.clone(),
                    kind: list.kind,
                    work_process: list.work_process.clone(),
                    port: list.port.clone(),
                    instances: ordered
                        .iter()
                        .filter(|(of, _)| *of == at)
                        .map(|&(_, one)| list.instances[one].clone())
                        .collect(),
                    failed_count: list.failed_count,
                    failed: list.failed.clone(),
                }
            })
            .collect())
    }

    /// The place in `lists` of each Work Process the query selects, and the
    /// places of its Instances it selects, as they are listed. A location
    /// beneath a Definition — an Instance's URI — selects only the
    /// Instances at or beneath it, and leaves a Definition holding none of
    /// them out.
    #[must_use]
    pub fn places(&self, lists: &[WorkProcessInstances]) -> Vec<(usize, Vec<usize>)> {
        let process = given(self.work_process.as_deref());
        let instance = given(self.instance.as_deref());
        let at = given(self.location.as_deref()).map(Scope::new);
        let kind = self.kind().ok().flatten();
        lists
            .iter()
            .enumerate()
            .filter(|(_, list)| kind.is_none_or(|kind| list.kind == kind))
            .filter(|(_, list)| process.is_none_or(|name| list.work_process == name))
            .filter_map(|(place, list)| {
                let reach = at.map_or(Reach::Above, |at| {
                    Reach::of(at, &InstanceUri::definition(list))
                });
                let beneath = |one: &WorkProcessInstance| match (reach, at) {
                    (Reach::Beneath, Some(at)) => {
                        Reach::of(at, &InstanceUri::listed(list, one)) == Reach::Above
                    }
                    _ => true,
                };
                let instances: Vec<usize> = list
                    .instances
                    .iter()
                    .enumerate()
                    .filter(|(_, one)| instance.is_none_or(|id| one.instance == id))
                    .filter(|(_, one)| beneath(one))
                    .map(|(place, _)| place)
                    .collect();
                let whole = instance.is_none() && reach == Reach::Above;
                (reach != Reach::Apart && (whole || !instances.is_empty()))
                    .then_some((place, instances))
            })
            .collect()
    }
}

/// Where a location stands to a URI: at or above it, beneath it, or apart
/// from it; compared with the URI and with the same on every node.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
enum Reach {
    Above,
    Beneath,
    Apart,
}

impl Reach {
    fn of(at: Scope<'_>, uri: &InstanceUri) -> Self {
        let across = uri.across();
        let reached = [uri.uri.as_str(), across.as_str()].map(Scope::new);
        if reached.iter().any(|one| at.contains(*one)) {
            Self::Above
        } else if reached.iter().any(|one| one.contains(at)) {
            Self::Beneath
        } else {
            Self::Apart
        }
    }
}

/// How long `one` ran: from when it started to when it stopped, or to
/// `now_unix_nanos` while it runs or waits; nothing before it started.
#[must_use]
pub fn duration_nanos(one: &WorkProcessInstance, now_unix_nanos: i64) -> u64 {
    let until = one.stopped_unix_nanos.unwrap_or(now_unix_nanos);
    u64::try_from(until.saturating_sub(one.started_unix_nanos)).unwrap_or(0)
}

/// Whether `column` is ordered greatest first unless asked otherwise: a time.
fn greatest_first(column: &str) -> bool {
    matches!(column, "started" | "duration")
}

/// What `one` of `list` is ordered by in `column`.
fn key(list: &WorkProcessInstances, one: &WorkProcessInstance, column: &str, now: i64) -> Key {
    match column {
        "name" => Key::Text(format!("{} {}", kind_name(list.kind), list.work_process)),
        "state" => Key::Text(one.state.clone()),
        "duration" => Key::Number(duration_nanos(one, now)),
        _ => Key::moment(one.started_unix_nanos),
    }
}

#[cfg(test)]
mod tests {
    use configure::fixture::test_cluster;
    use observe::WorkProcessInstance;

    use super::*;

    const SECOND: i64 = 1_000_000_000;

    fn list(node: &str, work_process: &str, ids: &[&str]) -> WorkProcessInstances {
        WorkProcessInstances {
            node: node.to_string(),
            work_process: work_process.to_string(),
            instances: ids
                .iter()
                .map(|id| WorkProcessInstance {
                    instance: (*id).to_string(),
                    ..WorkProcessInstance::default()
                })
                .collect(),
            ..WorkProcessInstances::default()
        }
    }

    #[test]
    fn the_query_chooses_where_the_work_process_and_one_instance() {
        let cluster = test_cluster();
        let (first, second) = (cluster.node_scope(0), cluster.node_scope(1));
        let lists = [
            list(&first, "Order in parts", &["a", "b"]),
            list(&first, "Order approval", &["c"]),
            list(&second, "Order in parts", &["d"]),
        ];
        let every = InstanceQuery::default();
        assert_eq!(every.places(&lists).len(), 3);
        let here = InstanceQuery {
            location: Some(first),
            ..InstanceQuery::default()
        };
        assert_eq!(here.places(&lists), [(0, vec![0, 1]), (1, vec![0])]);
        let named = InstanceQuery {
            work_process: Some("Order in parts".into()),
            ..InstanceQuery::default()
        };
        assert_eq!(named.places(&lists), [(0, vec![0, 1]), (2, vec![0])]);
        let one = InstanceQuery {
            instance: Some("b".into()),
            ..InstanceQuery::default()
        };
        let chosen = one.apply(&lists, 0).expect("chosen");
        assert_eq!(chosen.len(), 1, "only the Work Process holding it");
        assert_eq!(chosen[0].instances[0].instance, "b");
        let cluster_wide = InstanceQuery {
            location: Some(cluster.scope()),
            ..InstanceQuery::default()
        };
        assert_eq!(cluster_wide.apply(&lists, 0).expect("chosen").len(), 3);
    }

    #[test]
    fn each_step_of_an_instances_uri_chooses_what_lies_at_or_beneath_it() {
        let cluster = test_cluster();
        let (first, second) = (cluster.node_scope(0), cluster.node_scope(1));
        let mut lists = vec![
            list(&first, "Order in parts", &["a", "b"]),
            list(&second, "Order in parts", &["d"]),
            list(&first, "OrdersIn", &["m"]),
        ];
        lists[2].kind = InstanceKind::ReceiveLocation;
        lists[2].port = "Orders".to_string();
        let at = |location: String| InstanceQuery {
            location: Some(location),
            ..InstanceQuery::default()
        };
        let process = InstanceUri::definition(&lists[0]);
        assert_eq!(at(process.uri.clone()).places(&lists), [(0, vec![0, 1])]);
        let one = InstanceUri::listed(&lists[0], &lists[0].instances[1]);
        assert_eq!(
            at(one.uri).places(&lists),
            [(0, vec![1])],
            "an Instance's URI chooses it alone, its Definition holding it"
        );
        let port = &InstanceUri::listed(&lists[2], &lists[2].instances[0]).steps[2];
        assert_eq!(port.kind, "ReceivePort");
        assert_eq!(at(port.uri.clone()).places(&lists), [(2, vec![0])]);
        assert_eq!(
            at(process.across()).places(&lists),
            [(0, vec![0, 1]), (1, vec![0])],
            "without its node, the Work Process on every node"
        );
        assert!(
            at(format!("{}/Instance/none", process.uri))
                .places(&lists)
                .is_empty(),
            "an Instance none lists chooses nothing"
        );
    }

    /// Three Instances on two Work Processes: `a` started first and
    /// completed after a second, `b` and `c` started together and wait.
    fn three() -> Vec<WorkProcessInstances> {
        let node = test_cluster().node_scope(0);
        let mut lists = vec![
            list(&node, "Returns", &["c", "a"]),
            list(&node, "Order in parts", &["b"]),
        ];
        let set = |one: &mut WorkProcessInstance, state: &str, started: i64, stopped| {
            one.state = state.to_string();
            one.started_unix_nanos = started;
            one.stopped_unix_nanos = stopped;
        };
        set(&mut lists[0].instances[1], "completed", 0, Some(SECOND));
        set(&mut lists[0].instances[0], "waiting", 5 * SECOND, None);
        set(&mut lists[1].instances[0], "waiting", 5 * SECOND, None);
        lists
    }

    fn ids(lists: &[WorkProcessInstances], query: &InstanceQuery) -> Vec<String> {
        query
            .ordered(lists, 9 * SECOND)
            .expect("ordered")
            .into_iter()
            .map(|(list, one)| lists[list].instances[one].instance.clone())
            .collect()
    }

    #[test]
    fn instances_open_newest_started_first_the_identifier_breaking_a_tie() {
        let lists = three();
        let asked = |sort: &str, order: Option<&str>| InstanceQuery {
            sort: Some(sort.to_string()),
            order: order.map(str::to_string),
            ..InstanceQuery::default()
        };
        assert_eq!(
            ids(&lists, &InstanceQuery::default()),
            ["b", "c", "a"],
            "newest started first, across Work Processes; b before c by identifier"
        );
        assert_eq!(
            ids(&lists, &asked("started", Some("ascending"))),
            ["a", "b", "c"]
        );
        assert_eq!(
            ids(&lists, &asked("name", None)),
            ["b", "a", "c"],
            "Order in parts before Returns, from the start of the alphabet"
        );
        assert_eq!(ids(&lists, &asked("state", None)), ["a", "b", "c"]);
        assert_eq!(
            ids(&lists, &asked("duration", None)),
            ["b", "c", "a"],
            "four seconds waiting so far, then the one that ran a second"
        );
        assert_eq!(
            duration_nanos(&lists[0].instances[1], 9 * SECOND),
            1_000_000_000
        );
        assert_eq!(
            InstanceQuery {
                sort: Some("turns".into()),
                ..InstanceQuery::default()
            }
            .ordered(&lists, 0),
            Err(format!(
                "REFUSED: 'turns' is no column; the columns are {}.",
                COLUMNS.join(", ")
            ))
        );
        let grouped = InstanceQuery::default().apply(&lists, 0).expect("chosen");
        let returns: Vec<&str> = grouped[0]
            .instances
            .iter()
            .map(|one| one.instance.as_str())
            .collect();
        assert_eq!(returns, ["c", "a"], "each Work Process's in the same order");
    }

    #[test]
    fn the_query_chooses_a_kind_of_instance_by_its_word_and_refuses_another() {
        let node = test_cluster().node_scope(0);
        let mut lists = vec![
            list(&node, "OrdersIn", &["m"]),
            list(&node, "Order in parts", &["j"]),
            list(&node, "Billing", &["s"]),
        ];
        lists[0].kind = InstanceKind::ReceiveLocation;
        lists[2].kind = InstanceKind::SendLocation;
        let asked = |word: &str| InstanceQuery {
            kind: Some(word.to_string()),
            ..InstanceQuery::default()
        };
        assert_eq!(
            InstanceQuery::default().places(&lists).len(),
            3,
            "every kind"
        );
        assert_eq!(asked("receive-location").places(&lists), [(0, vec![0])]);
        assert_eq!(asked("work-process").places(&lists), [(1, vec![0])]);
        assert_eq!(asked("send-location").places(&lists), [(2, vec![0])]);
        assert_eq!(
            asked("dead-message").ordered(&lists, 0),
            Err(
                "REFUSED: 'dead-message' is no kind of Instance; the kinds are \
                 receive-location, work-process, send-location."
                    .to_string()
            )
        );
        assert_eq!(
            ids(
                &lists,
                &InstanceQuery {
                    sort: Some("name".into()),
                    ..asked("")
                }
            ),
            ["m", "s", "j"],
            "by kind, then name: Receive Location, Send Location, Work Process"
        );
    }
}
