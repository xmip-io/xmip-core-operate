//! A Subscription's filter as a designer edits it (ADR-0064): rows and
//! groups, a view of the compiled expression.
//!
//! The filter is one line of Xmip's expression language (`xmip-core-expression`,
//! ADR-0066, amendment 2026-11-28), compiled when the Application is
//! read; nothing here parses or prints it. What is here is the classic filter
//! dialog over it: **rows** of property, operator and value, gathered in And
//! and Or groups, with Not around any of them. [`structure`] and [`rows`] give
//! a filter's rows; [`expression()`] and [`text`] turn rows back into the tree
//! and its canonical line. A designer edits rows of words without writing
//! the language, and the text is rewritten — into the one canonical form —
//! only when the designer changes it; reading never reformats a line a
//! developer wrote.
//!
//! Every condition the language has is a row (ADR-0066 clause 3): its left
//! operand is the row's property, written in the language; its operator is
//! one of the language's [`expression::OPERATORS`]; its value is a literal
//! of one of [`kinds`], or — kind `expression` — anything the language can
//! write there, such as another name or what a `matches!` is one of. What is
//! not so is a row with Not around it.

use expression::{Comparison, Condition, Expression, KINDS, Operand, Place, Value};
use serde::{Deserialize, Serialize};

use crate::Refusal;

/// The row kind whose value is written in the expression language itself:
/// a name, a computed value, or what a `matches!` is one of.
pub const EXPRESSION: &str = "expression";

/// One part of a filter as a designer edits it.
#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(tag = "shape", rename_all = "kebab-case")]
pub enum FilterPart {
    /// A row: what is compared (`property`, in the language — usually a
    /// name such as `stream.http.header["x-channel"]`), one of the
    /// language's operators, and the value, written as text and read as
    /// `kind` — one of [`kinds`]. `is_some` and `is_none` take no value;
    /// their `value` and `kind` are empty.
    Condition {
        property: String,
        operator: String,
        value: String,
        kind: String,
    },
    /// Parts that must all hold (`and`) or of which one must (`or`).
    Group { join: Join, parts: Vec<FilterPart> },
    /// A part that must not hold.
    Not { part: Box<FilterPart> },
}

/// How a group's parts combine.
#[derive(Clone, Copy, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "kebab-case")]
pub enum Join {
    And,
    Or,
}

/// The kinds a row's value is read as, in the order a designer offers them:
/// the language's literal kinds, then [`EXPRESSION`].
#[must_use]
pub fn kinds() -> Vec<&'static str> {
    KINDS.iter().copied().chain([EXPRESSION]).collect()
}

/// A filter's text as rows and groups.
///
/// # Errors
/// The language's sentence when the text does not compile.
pub fn structure(filter: &str) -> Result<FilterPart, Refusal> {
    Expression::parse(filter)
        .map(|expression| rows(&expression))
        .map_err(|refused| Refusal::Malformed(refused.message))
}

/// A compiled filter as rows and groups. The outermost part is always a
/// group, so a designer has somewhere to add a row.
#[must_use]
pub fn rows(filter: &Expression) -> FilterPart {
    match part(filter.condition()) {
        group @ FilterPart::Group { .. } => group,
        other => FilterPart::Group {
            join: Join::And,
            parts: vec![other],
        },
    }
}

/// Rows and groups as the filter's canonical text.
///
/// # Errors
/// As [`expression`].
pub fn text(part: &FilterPart) -> Result<String, Refusal> {
    expression(part).map(|expression| expression.text().to_string())
}

/// Rows and groups compiled, with the canonical text. A group of one part
/// is that part.
///
/// # Errors
/// A row without a property, an operator the language does not have, a
/// value that does not read as its kind, or parts whose kinds cannot meet —
/// each said in a sentence that names the row.
pub fn expression(part: &FilterPart) -> Result<Expression, Refusal> {
    Expression::from_condition(condition(part)?)
        .map_err(|refused| Refusal::Invalid(refused.message))
}

fn part(condition: &Condition) -> FilterPart {
    let row = |left: &Operand, value: String, kind: &str| FilterPart::Condition {
        property: left.to_string(),
        operator: condition.operator().unwrap_or_default().to_string(),
        value,
        kind: kind.to_string(),
    };
    let valued = |left: &Operand, right: &Operand| match right {
        Operand::Literal(literal) => row(left, literal.raw(), literal.kind()),
        other => row(left, other.to_string(), EXPRESSION),
    };

    match condition {
        Condition::All(parts) => group(Join::And, parts),
        Condition::Any(parts) => group(Join::Or, parts),
        Condition::Not(inner) => FilterPart::Not {
            part: Box::new(part(inner)),
        },
        Condition::Compare { left, right, .. } => valued(left, right),
        Condition::Holds { value, part, .. } => valued(value, part),
        Condition::Matches { value, list } => {
            let items: Vec<String> = list.iter().map(ToString::to_string).collect();
            row(value, items.join(" | "), EXPRESSION)
        }
        Condition::Present { value, .. } => row(value, String::new(), ""),
    }
}

fn group(join: Join, parts: &[Condition]) -> FilterPart {
    FilterPart::Group {
        join,
        parts: parts.iter().map(part).collect(),
    }
}

fn condition(part: &FilterPart) -> Result<Condition, Refusal> {
    match part {
        FilterPart::Condition {
            property,
            operator,
            value,
            kind,
        } => row(property, operator, value, kind),
        FilterPart::Group { join, parts } => {
            let mut parts = parts.iter().map(condition).collect::<Result<Vec<_>, _>>()?;
            if parts.len() == 1 {
                return Ok(parts.remove(0));
            }
            Ok(match join {
                Join::And => Condition::All(parts),
                Join::Or => Condition::Any(parts),
            })
        }
        FilterPart::Not { part } => Ok(Condition::Not(Box::new(condition(part)?))),
    }
}

fn row(property: &str, operator: &str, value: &str, kind: &str) -> Result<Condition, Refusal> {
    if property.trim().is_empty() {
        return Err(Refusal::Invalid(format!(
            "a condition '{operator} {value}' requires a property"
        )));
    }
    let left = language(property, expression::operand)?;
    let right = || compared(property, value, kind);
    let holds = |value: Operand, place: Place| {
        let part = right()?;
        Ok(Condition::Holds { value, place, part })
    };

    if let Some(comparison) = Comparison::ALL
        .into_iter()
        .find(|comparison| comparison.spelling() == operator)
    {
        return Ok(Condition::Compare {
            left,
            comparison,
            right: right()?,
        });
    }
    match operator {
        "starts_with" => holds(left, Place::Start),
        "ends_with" => holds(left, Place::End),
        "contains" => holds(left, Place::Anywhere),
        "matches!" => Ok(Condition::Matches {
            value: left,
            list: if kind == EXPRESSION {
                language(value, expression::alternatives)?
            } else {
                vec![Value::read(property, value, kind).map_err(Refusal::Malformed)?]
            },
        }),
        "is_some" => Ok(Condition::Present {
            value: left,
            some: true,
        }),
        "is_none" => Ok(Condition::Present {
            value: left,
            some: false,
        }),
        other => Err(Refusal::Invalid(format!(
            "'{other}' is not an operator; a condition takes one of {}",
            expression::OPERATORS.join(", ")
        ))),
    }
}

/// A row's value: a literal read as its kind, or the language's own text.
fn compared(property: &str, value: &str, kind: &str) -> Result<Operand, Refusal> {
    if kind == EXPRESSION {
        language(value, expression::operand)
    } else {
        Value::read(property, value, kind)
            .map(Operand::Literal)
            .map_err(Refusal::Malformed)
    }
}

/// `text` read by the language, a refusal naming what was read.
fn language<T, E: std::fmt::Display>(
    text: &str,
    read: impl Fn(&str) -> Result<T, E>,
) -> Result<T, Refusal> {
    read(text).map_err(|refused| Refusal::Malformed(format!("'{text}': {refused}")))
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::assert_matches;

    /// Filters in the canonical form: each reads to rows that write it back
    /// byte for byte.
    const CANONICAL: [&str; 15] = [
        r#"message.MessageType == "Order" && !(message.Amount > 1000) && stream.http.header["x-channel"] == "web""#,
        r#"message.MessageType == "Order""#,
        "true",
        "false",
        r#"message.MessageType == "Order" && (message.Amount > 1000 || stream.http.header["x-urgent"].is_some()) && !message.Customer.starts_with("EU")"#,
        "message.Urgent != true && message.Amount <= -5",
        r#"matches!(message.Region, "EU" | "US") || (message.Amount + message.Tax >= 2000 && format!("{}-", message.Id) == message.Ref.unwrap_or("x-"))"#,
        "message.A == 1 && (message.B == 2 && message.C == 3)",
        "!(message.A == 1 || message.B == 2)",
        "!!(message.A == 1)",
        r#"message.OrderNo.regex(r"^INV-(\d+)$") == 12345"#,
        r#"message.Name == "O'Brien" && !matches!(message.Amount, 1 | 2) && message.A == message.B"#,
        r#"message.Note.is_none() || !message.Customer.ends_with("-00_2")"#,
        "(message.A == 1 || message.B == 2) && (message.C == 3 || message.D == 4)",
        r#"stream.party.sender.starts_with("a_b") && message.Customer.contains("100%")"#,
    ];

    #[test]
    fn canonical_text_to_rows_and_back_is_byte_exact() {
        for original in CANONICAL {
            let rows = structure(original).expect("reads");
            assert_matches!(rows, FilterPart::Group { .. }, "{original}");
            assert_eq!(text(&rows).expect("writes"), original);
        }
    }

    #[test]
    fn any_accepted_text_to_rows_and_back_is_its_canonical_equivalent() {
        for (written, canonical) in [
            (
                "message.MessageType==\"Order\"  &&message.Amount>1_000",
                "message.MessageType == \"Order\" && message.Amount > 1000",
            ),
            (
                "message.A == 1 || message.B == 2 && message.C == 3",
                "message.A == 1 || (message.B == 2 && message.C == 3)",
            ),
            ("(message.A == 1)", "message.A == 1"),
            ("message[\"Amount\"] > - 5", "message[\"Amount\"] > -5"),
            ("message.A == r\"x\"", "message.A == \"x\""),
        ] {
            let rows = structure(written).expect("reads");
            let back = text(&rows).expect("writes");
            assert_eq!(back, canonical, "{written}");
            assert_eq!(
                Expression::parse(&back).expect("compiles"),
                Expression::parse(written).expect("compiles"),
                "{written} means what its canonical text means"
            );
        }
    }

    #[test]
    fn the_rows_are_the_filter_dialog() {
        let FilterPart::Group { join, parts } = structure(CANONICAL[4]).expect("reads") else {
            panic!("a group");
        };

        assert_eq!(join, Join::And);
        assert_eq!(
            parts[0],
            FilterPart::Condition {
                property: "message.MessageType".to_string(),
                operator: "==".to_string(),
                value: "Order".to_string(),
                kind: "text".to_string(),
            }
        );
        let FilterPart::Group { join, parts: inner } = &parts[1] else {
            panic!("an or group");
        };
        assert_eq!(*join, Join::Or);
        assert_eq!(
            inner[1],
            FilterPart::Condition {
                property: "stream.http.header[\"x-urgent\"]".to_string(),
                operator: "is_some".to_string(),
                value: String::new(),
                kind: String::new(),
            }
        );
        assert_matches!(&parts[2], FilterPart::Not { .. });

        let listed = structure("matches!(message.Region, \"EU\" | \"US\")").expect("reads");
        let FilterPart::Group { parts, .. } = listed else {
            panic!("a group");
        };
        assert_eq!(
            parts[0],
            FilterPart::Condition {
                property: "message.Region".to_string(),
                operator: "matches!".to_string(),
                value: "\"EU\" | \"US\"".to_string(),
                kind: EXPRESSION.to_string(),
            }
        );
        assert_eq!(
            kinds(),
            ["text", "integer", "decimal", "boolean", "expression"]
        );
    }

    #[test]
    fn a_row_that_does_not_read_is_refused_in_words() {
        let row = |operator: &str, value: &str, kind: &str| FilterPart::Condition {
            property: "message.Amount".to_string(),
            operator: operator.to_string(),
            value: value.to_string(),
            kind: kind.to_string(),
        };

        assert_eq!(
            text(&row(">", "about ten", "integer"))
                .expect_err("not a number")
                .to_string(),
            "message.Amount compares with 'about ten', which is not an integer"
        );
        assert_matches!(text(&row("=", "1", "integer")), Err(Refusal::Invalid(_)));
        assert_matches!(text(&row("==", "1", "number")), Err(_));
        assert_matches!(
            text(&row("starts_with", "1", "integer")),
            Err(_),
            "starts_with reads text"
        );
        assert_matches!(text(&row("==", "message.Limit +", EXPRESSION)), Err(_));
        assert_eq!(
            text(&row(">", "10.5", "decimal")).expect("reads"),
            "message.Amount > 10.5"
        );
        assert_eq!(
            text(&row(">", "10", "integer")).expect("reads"),
            "message.Amount > 10"
        );
        assert_eq!(
            text(&row("matches!", "EU", "text")).expect("a list of one"),
            "matches!(message.Amount, \"EU\")"
        );
        let nameless = FilterPart::Condition {
            property: " ".to_string(),
            operator: "==".to_string(),
            value: "1".to_string(),
            kind: "integer".to_string(),
        };
        assert!(
            text(&nameless)
                .expect_err("no property")
                .to_string()
                .contains("requires a property")
        );
    }

    #[test]
    fn text_that_does_not_compile_is_refused_in_the_language_s_words() {
        assert_matches!(
            structure("{ equals = { property = \"A\" } }"),
            Err(Refusal::Malformed(_))
        );
        assert!(
            structure("message.A = 1")
                .expect_err("=")
                .to_string()
                .contains("==")
        );
        assert_matches!(structure("1 == \"x\""), Err(Refusal::Malformed(_)));
    }
}
