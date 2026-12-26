//! How a surface says things to a person, once (ADR-0052 clause 1): a mood
//! as a word and what it means, a rollup, an age, a figure, the pressure on
//! what a node bounds and what each of its figures means, and the sentences
//! every surface says when there is nothing to say. A mood's word and
//! meaning, a counted kind's and what its figure means are `observe`'s; a
//! stage's title is `node::Stage`'s.

use observe::{Counted, Figure, Health, HealthRecord, grouped};

use crate::surface::figures::{Figures, KINDS};
use crate::surface::pressure_figures::PressureFigures;

use crate::surface::scope_tree;

/// A mood as a word, lower case.
#[must_use]
pub fn mood(health: Health) -> &'static str {
    health.word()
}

/// What a mood means, in one sentence: the tooltip a surface gives it
/// beside its evidence and the line a text surface prints for it
/// (`observe::Health::meaning`).
#[must_use]
pub fn mood_meaning(health: Health) -> &'static str {
    health.meaning()
}

/// A mood as a word, or `nothing recorded` where none is.
#[must_use]
pub fn mood_or_nothing(health: Option<Health>) -> &'static str {
    health.map_or("nothing recorded", mood)
}

/// A counted kind as a word.
#[must_use]
pub fn kind(counted: Counted) -> &'static str {
    counted.word()
}

/// What a counted kind's figure means, in one sentence: its description,
/// the line an exporter writes beside it and the tooltip a surface gives it
/// (`observe::Figure::of`; ADR-0076 clause 5).
#[must_use]
pub fn meaning(counted: Counted) -> &'static str {
    Figure::of(counted).description
}

/// What `records` roll up to, as a word.
#[must_use]
pub fn rollup(records: &[HealthRecord]) -> &'static str {
    mood_or_nothing(scope_tree::rollup(records))
}

/// A value, or a dash where it is empty or blank.
#[must_use]
pub fn value(value: &str) -> &str {
    if value.trim().is_empty() {
        "—"
    } else {
        value
    }
}

/// How long ago `observed` was at `now`, both Unix nanoseconds, as
/// [`lasted`] says a time; never negative.
#[must_use]
pub fn age(observed: i64, now: i64) -> String {
    let age = u64::try_from(now.saturating_sub(observed)).unwrap_or(0);
    let mut said = lasted(age);
    said.push_str(" ago");
    said
}

/// How long `nanos` is, as a person reads it: seconds under a minute,
/// minutes under an hour, else hours — how long an Instance ran, and how
/// long ago a thing was.
#[must_use]
pub fn lasted(nanos: u64) -> String {
    let seconds = nanos / 1_000_000_000;

    if seconds < 60 {
        format!("{seconds}s")
    } else if seconds < 3_600 {
        format!("{}m", seconds / 60)
    } else {
        format!("{}h", seconds / 3_600)
    }
}

/// A figure with its thousands grouped, or a dash where none was published.
#[must_use]
pub fn figure(value: Option<u64>) -> String {
    value.map_or_else(|| "–".to_string(), grouped)
}

/// The six figures, each named as a person reads it.
#[must_use]
pub fn figures(figures: &Figures) -> String {
    const NAMES: [&str; 6] = [
        "Streams", "Messages", "Journeys", "Bytes", "Retrying", "Failed",
    ];

    named_figures(
        NAMES
            .iter()
            .zip(KINDS)
            .map(|(name, counted)| (*name, figure(figures.of(counted)))),
    )
}

/// The pressure on what a node bounds, each figure published as its word
/// and its figure, `threads 40  threads_most 48`; empty where none was.
#[must_use]
pub fn pressure(pressure: &PressureFigures) -> String {
    named_figures(
        pressure
            .published()
            .map(|(counted, value)| (kind(counted), figure(Some(value)))),
    )
}

/// Each name and its figure, `name figure`, two spaces between them.
fn named_figures<'a>(named: impl Iterator<Item = (&'a str, String)>) -> String {
    let mut said = String::new();
    for (name, figure) in named {
        if !said.is_empty() {
            said.push_str("  ");
        }
        said.push_str(name);
        said.push(' ');
        said.push_str(&figure);
    }
    said
}

/// Nothing is recorded at `scope` on the surface `source`.
#[must_use]
pub fn nothing_at(scope: &str, source: &str) -> String {
    format!("Nothing at {scope} ({source}).")
}

/// Nothing is beneath `scope` on the surface `source`.
#[must_use]
pub fn nothing_beneath(scope: &str, source: &str) -> String {
    format!("Nothing beneath {scope} ({source}).")
}

/// Nothing is measured at `scope` on the surface `source`.
#[must_use]
pub fn nothing_measured(scope: &str, source: &str) -> String {
    format!("Nothing measured at {scope} ({source}).")
}

/// Why a program that states no audit directory has no audit to read.
pub const NO_AUDIT_DIRECTORY: &str = "No audit directory is stated — neither \
    Xmip:AuditDirectory in this program's configuration nor XMIP_AUDIT_DIRECTORY — so its \
    records go to the operating system's log, and there is no audit here to read.";

/// An RFC 3339 time without its fractional seconds, its zone kept.
#[must_use]
pub fn to_the_second(at: &str) -> String {
    let bytes = at.as_bytes();

    if bytes.len() <= 19 || bytes[19] != b'.' {
        return at.to_string();
    }

    let zone = 20
        + bytes[20..]
            .iter()
            .take_while(|byte| byte.is_ascii_digit())
            .count();
    format!("{}{}", &at[..19], &at[zone..])
}

/// A stage's title, `Work Process`; the word itself where it is no stage.
#[must_use]
pub fn stage(stage: &str) -> String {
    node::Stage::named(stage)
        .map_or(stage, |stage| stage.title())
        .to_string()
}

/// What an operator does about an act that was sent and never answered: it is
/// neither taken nor refused, and repeating it blind may do it twice.
pub const UNCERTAIN_ACT: &str =
    "The act may have been done: check the state of its object before repeating it.";

/// What a process stage holding Subscriptions alone says.
pub const NO_WORK_PROCESS: &str = "no Work Process placed";

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn an_age_is_seconds_then_minutes_then_hours_and_never_negative() {
        let second = 1_000_000_000;

        assert_eq!(age(0, 59 * second), "59s ago");
        assert_eq!(age(0, 61 * second), "1m ago");
        assert_eq!(age(0, 3_700 * second), "1h ago");
        assert_eq!(age(10 * second, 0), "0s ago");
        assert_eq!(lasted(125_000_000_000), "2m", "how long, said alike");
    }

    #[test]
    fn a_figure_is_grouped_or_a_dash_and_a_time_loses_its_fraction() {
        assert_eq!(figure(Some(12_345)), "12,345");
        assert_eq!(figure(None), "–");
        assert_eq!(
            to_the_second("2026-09-11T12:00:00.1234567+00:00"),
            "2026-09-11T12:00:00+00:00"
        );
        assert_eq!(
            to_the_second("2026-09-11T12:00:00Z"),
            "2026-09-11T12:00:00Z"
        );
        assert_eq!(value(" "), "—");
    }

    #[test]
    fn the_pressure_says_what_was_published_and_each_figure_means_observe_s_words() {
        let mut pressed = PressureFigures::none("a");
        assert_eq!(pressure(&pressed), "");

        pressed.values[0] = Some(40);
        pressed.values[1] = Some(48);
        pressed.values[9] = Some(2_500_000);

        assert_eq!(
            pressure(&pressed),
            "threads 40  threads_most 48  room_bytes 2,500,000"
        );
        for counted in Counted::ALL {
            assert_eq!(meaning(counted), Figure::of(counted).description);
        }
        assert!(meaning(Counted::Waited).contains("milliseconds"));
    }
}
