//! Measured rates with a time denominator chosen at runtime, once for every surface.
//! The rate remains per second internally; the display scales its value and unit together.

use observe::Counted;

/// A numeric rate, optionally prefixed by its counted kind and a colon.
/// Quantity names belong between the value and its calculated denominator.
///
/// # Errors
/// An unknown counted kind or a rate that is not numeric.
pub fn named_rate(text: &str) -> Result<String, String> {
    let (kind, number) = text
        .split_once(':')
        .map_or((None, text), |(kind, number)| (Some(kind), number));
    let number = number.parse::<f64>().map_err(|why| why.to_string())?;
    let Some(kind) = kind else {
        return Ok(rate(number));
    };
    let kind = Counted::named(kind).ok_or_else(|| format!("Unknown quantity: {kind}"))?;
    if kind == Counted::Bytes {
        return Ok(byte_rate(number));
    }
    let measured = rate(number);
    Ok(measured.split_once('/').map_or_else(
        || measured.clone(),
        |(value, time)| {
            let word = match (kind, value) {
                (Counted::RetryAttempts, "1") => "retry attempt",
                (Counted::RetryAttempts, _) => "retry attempts",
                (Counted::RetrySuccesses, "1") => "successful retry",
                (Counted::RetrySuccesses, _) => "successful retries",
                (_, "1") => kind.word().trim_end_matches('s'),
                _ => kind.word(),
            };
            format!("{value} {word}/{time}")
        },
    ))
}

/// Choose the shortest period that carries a whole item, up to a day.
/// A measured stop stays zero per second. An unavailable rate stays unknown.
fn scaled(per_second: f64) -> Option<(f64, &'static str)> {
    if !per_second.is_finite() || per_second < 0.0 {
        return None;
    }
    if per_second == 0.0 {
        return Some((0.0, "s"));
    }
    let periods = [(0.001, "ms"), (1.0, "s"), (60.0, "min"), (3_600.0, "h")];
    let (seconds, unit) = periods
        .into_iter()
        .find(|(seconds, _)| per_second * seconds >= 1.0)
        .unwrap_or((86_400.0, "d"));
    Some((per_second * seconds, unit))
}

/// A measured count rate with its time unit chosen at display time.
#[must_use]
pub fn rate(per_second: f64) -> String {
    let Some((value, unit)) = scaled(per_second) else {
        return "–".to_string();
    };
    if value == 0.0 {
        return "0/s".to_string();
    }
    let figure = if value < 0.005 {
        "<0.01".to_string()
    } else if value < 0.05 {
        trimmed(value, 2)
    } else if value < 9.95 {
        trimmed(value, 1)
    } else {
        format!("{value:.0}")
    };
    format!("{figure}/{unit}")
}

fn trimmed(value: f64, precision: usize) -> String {
    format!("{value:.precision$}")
        .trim_end_matches('0')
        .trim_end_matches('.')
        .to_string()
}

/// Payload size in decimal units; no absent or invalid value becomes zero.
#[must_use]
pub fn byte_size(bytes: f64) -> String {
    if !bytes.is_finite() || bytes < 0.0 {
        return "–".to_string();
    }
    if bytes > 0.0 && bytes < 0.005 {
        return "<0.01 B".to_string();
    }
    let units = ["B", "KB", "MB", "GB", "TB", "PB", "EB"];
    let mut value = bytes;
    let mut unit = 0;
    while value >= 999.95 && unit < units.len() - 1 {
        value /= 1_000.0;
        unit += 1;
    }
    format!("{} {}", trimmed(value, 2), units[unit])
}

/// Choose the period from bytes moved, then scale that period's payload size.
#[must_use]
pub fn byte_rate(per_second: f64) -> String {
    scaled(per_second).map_or_else(
        || "–".to_string(),
        |(bytes, unit)| format!("{}/{unit}", byte_size(bytes)),
    )
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn quantity_belongs_between_the_number_and_the_time_unit() {
        for (input, said) in [
            ("streams:70", "70 streams/s"),
            ("messages:0.5", "30 messages/min"),
            ("journeys:2000", "2 journeys/ms"),
            ("bytes:1500000", "1.5 KB/ms"),
            ("streams:0", "0 streams/s"),
            ("streams:NaN", "–"),
            ("70", "70/s"),
        ] {
            assert_eq!(named_rate(input).as_deref(), Ok(said));
        }
        assert!(named_rate("unknown:70").is_err());
        assert!(named_rate("streams:bad").is_err());
    }

    #[test]
    fn bytes_use_decimal_sizes_and_sparse_payloads_have_a_calculated_time_unit() {
        for (bytes, said) in [
            (0.0, "0 B"),
            (1_000.0, "1 KB"),
            (1_500_000.0, "1.5 MB"),
            (1_000_000_000_000.0, "1 TB"),
        ] {
            assert_eq!(byte_size(bytes), said);
        }
        assert_eq!(byte_rate(1.0 / 86_400.0), "1 B/d");
        assert_eq!(byte_rate(1.0 / 3_600.0), "1 B/h");
        assert_eq!(byte_rate(999.0), "999 B/s");
        assert_eq!(byte_rate(0.001 / 86_400.0), "<0.01 B/d");
        assert_eq!(byte_rate(5_000.0), "5 B/ms");
        assert_eq!(byte_rate(1.0 / 60.0), "1 B/min");
        assert_eq!(byte_rate(0.0), "0 B/s");
        assert_eq!(byte_rate(f64::NAN), "–");
    }

    #[test]
    fn scales_the_value_and_time_unit_together_including_seconds() {
        for (rate_value, said) in [
            (12_000.0, "12/ms"),
            (1_234.0, "1.2/ms"),
            (1_000.0, "1/ms"),
            (999.0, "999/s"),
            (12.0, "12/s"),
            (1.0, "1/s"),
            (1.0 / 30.0, "2/min"),
            (1.0 / 3_600.0, "1/h"),
            (1.0 / 86_400.0, "1/d"),
            (0.5 / 86_400.0, "0.5/d"),
            (0.0, "0/s"),
        ] {
            assert_eq!(rate(rate_value), said);
        }
    }

    #[test]
    fn unknown_and_tiny_rates_do_not_claim_no_traffic() {
        assert_eq!(rate(f64::NAN), "–");
        assert_eq!(rate(f64::INFINITY), "–");
        assert_eq!(rate(-1.0), "–");
        assert_eq!(rate(0.001 / 86_400.0), "<0.01/d");
        assert_eq!(rate(0.01 / 86_400.0), "0.01/d");
    }
}
