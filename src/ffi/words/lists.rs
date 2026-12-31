//! A noun's list chosen and ordered as a query asks, answered by place in
//! the list a surface handed over — the very JSON sections 14, 15 and 16
//! hand it — and the words a row of it shows: `operate::surface`'s three
//! queries and `list_order`, the one order every surface sorts by.
#![expect(
    unsafe_code,
    reason = "each export reads the texts a surface handed over and writes its answer where it \
              was told"
)]

mod entry;

use abi::ffi::{Str, status};
use abi::operate::words::{list, list_word};
use observe::{EventSubscription, Subscription, WorkProcessInstances, XmipDeadMessage};
use serde::Deserialize;
use serde_json::{Value, json};

use self::entry::Listed;
use crate::Refusal;
use crate::ffi::rule::fill;
use crate::ffi::text::{answer, json_of};
use crate::surface::dead_message_query::{self, XmipDeadMessageQuery};
use crate::surface::event_subscription_query::{self, EventSubscriptionQuery};
use crate::surface::instance_query::{self, InstanceQuery};
use crate::surface::subscription_query::{self, SubscriptionQuery};

/// `xmip_list_query_v1`: the list `entries` (`XMIP_LIST_*`, its section's
/// JSON) chosen and ordered as `query` asks — `{"pattern", "location",
/// "name" | "id" | "message", "sort", "order"}` — answered as
/// `{"places": [...]}`, each a place in the list, and for Event
/// subscriptions `"unheard"`, the places of the members not heard that
/// stand there; for Instances, chosen by `"kind"` too, `"instances"`,
/// each chosen Definition's in the order asked, `"ordered"`, every one
/// chosen as its Definition's place and its own, in that order, and the
/// `"column"` and whether `"descending"`, each column's own direction
/// where none is asked; `XMIP_E_INVALID` with the REFUSED sentence of a
/// column, an order or a kind the list does not take, `XMIP_E_MALFORMED`
/// where the list or the query does not read as JSON of its shape.
///
/// # Safety
/// Both texts readable for their lengths; `out` has room for `cap` bytes;
/// `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_list_query_v1(
    which: i32,
    entries: Str<'_>,
    query: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is `answer`'s, passed on whole.
    unsafe {
        answer(entries, query, out, cap, out_len, |entries, query| {
            let entries: Listed = json_of(entries, "the list is not JSON: ")?;
            let query = if query.is_empty() { "{}" } else { query };
            let query: Query = json_of(query, "the query is not JSON: ")?;
            Ok(chosen(which, entries, query)?.to_string())
        })
    }
}

/// What a query asks, each member left out where it asks nothing of it; a
/// member no list's query takes is refused.
#[derive(Default, Deserialize)]
#[serde(default, deny_unknown_fields)]
struct Query {
    pattern: Option<String>,
    location: Option<String>,
    name: Option<String>,
    id: Option<u64>,
    message: Option<String>,
    kind: Option<String>,
    work_process: Option<String>,
    instance: Option<String>,
    sort: Option<String>,
    order: Option<String>,
}

fn chosen(which: i32, entries: Listed, query: Query) -> Result<Value, Refusal> {
    match which {
        list::SUBSCRIPTIONS => {
            let asked = SubscriptionQuery {
                pattern: query.pattern,
                location: query.location,
                name: query.name,
                sort: query.sort,
                order: query.order,
            };
            let subscriptions: Vec<Subscription> = entries
                .subscriptions
                .into_iter()
                .map(Subscription::from)
                .collect();
            Ok(json!({ "places": asked.places(&subscriptions)? }))
        }
        list::EVENT_SUBSCRIPTIONS => {
            let asked = EventSubscriptionQuery {
                pattern: query.pattern,
                location: query.location,
                id: query.id,
                sort: query.sort,
                order: query.order,
            };
            let subscriptions: Vec<EventSubscription> = entries
                .event_subscriptions
                .into_iter()
                .map(EventSubscription::from)
                .collect();
            let unheard: Vec<observe::Unheard> = entries
                .unheard
                .into_iter()
                .map(observe::Unheard::from)
                .collect();
            Ok(json!({
                "places": asked.places(&subscriptions)?,
                "unheard": asked.unheard_places(&unheard),
            }))
        }
        list::DEAD_MESSAGES => {
            let asked = XmipDeadMessageQuery {
                pattern: query.pattern,
                location: query.location,
                message: query.message,
                sort: query.sort,
                order: query.order,
            };
            let dead: Vec<XmipDeadMessage> = entries
                .dead_messages
                .into_iter()
                .map(XmipDeadMessage::from)
                .collect();
            Ok(json!({ "places": asked.places(&dead)? }))
        }
        list::INSTANCES => {
            let asked = InstanceQuery {
                location: query.location,
                kind: query.kind,
                work_process: query.work_process,
                instance: query.instance,
                sort: query.sort,
                order: query.order,
            };
            // Each entry keeps its place: one that does not read is read as
            // an empty one, never dropped, so no place after it shifts.
            let lists: Vec<WorkProcessInstances> = entries
                .work_process_instances
                .into_iter()
                .map(|list| serde_json::from_value(list).unwrap_or_default())
                .collect();
            // Every Instance chosen in the order asked, and each Work Process's
            // in that order too.
            let sorted = asked.order()?;
            let ordered = asked.ordered(&lists, observe::now_unix_nanos())?;
            let places: Vec<usize> = asked.places(&lists).into_iter().map(|(at, _)| at).collect();
            let selected: Vec<&WorkProcessInstances> =
                places.iter().map(|&at| &lists[at]).collect();
            let populations: Vec<_> = entries
                .process_populations
                .into_iter()
                .filter(|population| {
                    asked.location.as_deref().is_none_or(|scope| {
                        node::Scope::new(scope).contains(node::Scope::new(&population.cluster))
                    }) && asked
                        .work_process
                        .as_deref()
                        .is_none_or(|name| name == population.work_process)
                        && asked
                            .kind
                            .as_deref()
                            .is_none_or(|kind| kind == "work-process")
                })
                .collect();
            let lifecycle = crate::surface::process_monitor::ProcessMonitor::with_populations(
                &selected,
                &populations,
            );
            let instances: Vec<Vec<usize>> = places
                .iter()
                .map(|at| {
                    ordered
                        .iter()
                        .filter(|(list, _)| list == at)
                        .map(|&(_, one)| one)
                        .collect()
                })
                .collect();
            Ok(json!({
                "places": places,
                "lifecycle": lifecycle,
                "instances": instances,
                "ordered": ordered,
                "column": sorted.column,
                "descending": sorted.descending,
            }))
        }
        _ => Err(Refusal::Invalid(format!(
            "{which} is no list of section 28.3"
        ))),
    }
}

/// `xmip_list_columns_v1`: the columns the list `which` sorts by, the first
/// its default, static.
///
/// # Safety
/// `out` has room for `cap` strings; `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_list_columns_v1(
    which: i32,
    out: *mut Str<'_>,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    abi::guarded(status::PANIC, || {
        let columns: &[&str] = match which {
            list::SUBSCRIPTIONS => &subscription_query::COLUMNS,
            list::EVENT_SUBSCRIPTIONS => &event_subscription_query::COLUMNS,
            list::DEAD_MESSAGES => &dead_message_query::COLUMNS,
            list::INSTANCES => &instance_query::COLUMNS,
            _ => return status::INVALID,
        };
        // SAFETY: per the contract above.
        unsafe { fill(columns.iter().copied().map(Str::new), out, cap, out_len) };
        status::OK
    })
}

/// `xmip_list_words_v1`: the word `which` (`XMIP_LIST_WORD_*`) a row shows,
/// from its two texts: a Subscription's scope from its node and name, a
/// Dead Message Queue entry's from its node and Message, who an Event
/// subscriber is from its declared name and its Party, and a member not
/// heard from the node that does not hear it and what it says.
///
/// # Safety
/// Both texts readable for their lengths; `out` has room for `cap` bytes;
/// `out_len` is writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_list_words_v1(
    which: i32,
    first: Str<'_>,
    second: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller's contract is `answer`'s, passed on whole.
    unsafe {
        answer(
            first,
            second,
            out,
            cap,
            out_len,
            |first, second| match which {
                list_word::SUBSCRIPTION_SCOPE => Ok(subscription_query::scope(&Subscription {
                    node: first.to_string(),
                    name: second.to_string(),
                    ..Subscription::default()
                })),
                list_word::DEAD_MESSAGE_SCOPE => Ok(dead_message_query::scope(&XmipDeadMessage {
                    node: first.to_string(),
                    message: second.to_string(),
                    ..XmipDeadMessage::default()
                })),
                list_word::EVENT_WHO => Ok(event_subscription_query::who(&EventSubscription {
                    subscriber: first.to_string(),
                    party: second.to_string(),
                    ..EventSubscription::default()
                })
                .to_string()),
                list_word::UNHEARD_LINE => Ok(event_subscription_query::said_by(first, second)),
                _ => Err(Refusal::Invalid(format!(
                    "{which} is no word of section 28.3"
                ))),
            },
        )
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use abi::operate::words::{ListColumnsFn, ListQueryFn, SentenceFn};

    #[test]
    fn the_exports_have_the_shapes_the_binding_declares() {
        let _: ListQueryFn = xmip_list_query_v1;
        let _: ListColumnsFn = xmip_list_columns_v1;
        let _: SentenceFn = xmip_list_words_v1;
    }

    /// The list and query read as the export reads them, then chosen.
    fn chosen_of(which: i32, entries: &Value, query: &Value) -> Result<Value, Refusal> {
        let (entries, query) = (entries.to_string(), query.to_string());
        chosen(
            which,
            json_of(&entries, "the list is not JSON: ")?,
            json_of(&query, "the query is not JSON: ")?,
        )
    }

    #[test]
    fn storage_population_queries_remain_in_the_selected_configuration() {
        use observe::process_lifecycle::{ProcessLifecycle, ProcessPopulation};
        let fixture = configure::fixture::test_cluster();
        let first = fixture.scope();
        let second = format!("xmip:///{}", fixture.other());
        let storage = &fixture.with_role("storage").name;
        let population = |cluster: &str, active| ProcessPopulation {
            node: format!("{cluster}/node/{storage}"),
            cluster: cluster.to_string(),
            work_process: "Orders".to_string(),
            lifecycle: Some(ProcessLifecycle {
                active,
                waiting: active,
                complete: true,
                ..ProcessLifecycle::default()
            }),
        };
        let entries = json!({"process_populations": [
            population(&first, 7), population(&second, 99)]});
        let answer = chosen_of(
            list::INSTANCES,
            &entries,
            &json!({"location": first, "kind": "work-process"}),
        )
        .expect("selected");
        assert_eq!(answer["lifecycle"]["active"], "7");
        assert_eq!(
            answer["lifecycle"]["definitions"]
                .as_array()
                .expect("rows")
                .len(),
            1
        );
        assert_eq!(
            answer["places"],
            json!([]),
            "populations are not fake Instance rows"
        );
    }

    #[test]
    fn a_list_is_chosen_and_ordered_by_place_or_refused_in_words() {
        let test = configure::fixture::test_cluster();
        let (a, b) = (test.node_scope(0), test.node_scope(1));
        let entries = json!({ "subscriptions": [
            { "node": b, "name": "Orders", "state": "active", "held": 1 },
            { "node": a, "name": "billing", "state": "paused", "held": 9 },
            { "node": a, "name": "Audit", "state": "active", "held": 2 },
        ]});

        let ordinal = chosen_of(list::SUBSCRIPTIONS, &entries, &json!({}))
            .expect("every Subscription should be chosen");
        assert_eq!(
            ordinal["places"],
            json!([2, 0, 1]),
            "upper case first, ordinally"
        );

        let held = json!({ "sort": "held", "order": "descending", "location": a });
        let held = chosen_of(list::SUBSCRIPTIONS, &entries, &held)
            .expect("the node's Subscriptions should be chosen");
        assert_eq!(held["places"], json!([1, 2]));

        let instances = json!({ "work_process_instances": [
            { "node": a, "work_process": "Returns", "instances": [
                { "instance": "c", "state": "waiting", "started_unix_nanos": 5_000_000_000_i64 },
                { "instance": "a", "state": "completed", "started_unix_nanos": 1_000_000_000_i64,
                  "stopped_unix_nanos": 2_000_000_000_i64 },
            ]},
            { "node": b, "kind": "send-location", "work_process": "BillingHttps", "instances": [
                { "instance": "b", "state": "waiting", "started_unix_nanos": 5_000_000_000_i64 },
            ]},
        ]});
        let newest = chosen_of(list::INSTANCES, &instances, &json!({}))
            .expect("every Instance should be chosen");
        assert_eq!(
            newest["ordered"],
            json!([[1, 0], [0, 0], [0, 1]]),
            "newest started first, the identifier breaking the tie"
        );
        assert_eq!(newest["instances"], json!([[0, 1], [0]]));
        assert_eq!(
            (&newest["column"], &newest["descending"]),
            (&json!("started"), &json!(true))
        );
        let by_name = json!({ "sort": "name", "location": a });
        let by_name = chosen_of(list::INSTANCES, &instances, &by_name)
            .expect("the node's Instances should be chosen");
        assert_eq!(by_name["ordered"], json!([[0, 1], [0, 0]]));
        let sent = chosen_of(
            list::INSTANCES,
            &instances,
            &json!({ "kind": "send-location" }),
        )
        .expect("the Send Location's Instances should be chosen");
        assert_eq!(sent["ordered"], json!([[1, 0]]));
        let no_kind = chosen_of(list::INSTANCES, &instances, &json!({ "kind": "dead" }))
            .expect_err("a kind no Instance has should be refused");
        assert!(
            no_kind
                .to_string()
                .starts_with("REFUSED: 'dead' is no kind"),
            "a kind no Instance has is refused in words: {no_kind}"
        );

        let refused = chosen_of(list::SUBSCRIPTIONS, &entries, &json!({ "sort": "colour" }))
            .expect_err("a column the list does not have should be refused");
        assert_eq!(
            (refused.status(), refused.to_string()),
            (
                status::INVALID,
                format!(
                    "REFUSED: 'colour' is no column; the columns are {}.",
                    subscription_query::COLUMNS.join(", ")
                )
            )
        );
    }

    #[test]
    fn a_query_naming_what_no_list_takes_is_refused_by_name() {
        let refused = serde_json::from_str::<Query>(r#"{"colour":"green"}"#)
            .err()
            .expect("an unknown member should be refused");
        assert!(refused.to_string().contains("colour"), "{refused}");
    }
}
