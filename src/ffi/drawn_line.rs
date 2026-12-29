//! `xmip_operate.h` section 32, the lines of a map: every line of one
//! drawing as `observe::topology::drawn_line` draws it — the way it takes
//! between the boxes, its curve, the points on it a surface writes or pulses
//! at, and how far it reaches — so the Web, the Desktop, the phone and the
//! designer draw a line alike. Nothing here touches a running node.
//!
//! In `ffi/`, the one folder of this crate that may hold unsafe code
//! (ADR-0050, amendment 2026-11-16).
#![expect(
    unsafe_code,
    reason = "the export reads the text a surface handed over and writes its answer where it \
              was told"
)]

use abi::ffi::Str;
use observe::topology::drawn_line::{DrawnLine, HALF_HEIGHT, HALF_WIDTH, Point, Spot};
use serde::{Deserialize, Serialize};

use crate::Refusal;
use crate::ffi::text::answer;

/// One drawing: its boxes, and the lines between them by their places.
#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct Drawing {
    boxes: Vec<Boxed>,
    lines: Vec<Asked>,
}

#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct Boxed {
    x: f64,
    y: f64,
    #[serde(default = "half_width")]
    half_width: f64,
    #[serde(default = "half_height")]
    half_height: f64,
    /// Whether it stands outside the frame, as a Party does.
    #[serde(default)]
    outside: bool,
    /// Whether a line may cross it: a frame's edge, not a box.
    #[serde(default)]
    crossed: bool,
}

const fn half_width() -> f64 {
    HALF_WIDTH
}

const fn half_height() -> f64 {
    HALF_HEIGHT
}

#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct Asked {
    from: usize,
    to: usize,
    #[serde(default)]
    way: Way,
    #[serde(default)]
    at: Vec<f64>,
}

/// The way a line is asked to take.
#[derive(Clone, Copy, Default, Deserialize)]
#[serde(rename_all = "lowercase")]
enum Way {
    /// Round what stands between its ends.
    #[default]
    Around,
    Straight,
    /// One curve, straight down at both ends.
    Down,
}

#[derive(Serialize)]
struct Drawn {
    lines: Vec<Line>,
}

#[derive(Serialize)]
struct Line {
    path: String,
    points: Vec<Point>,
    reach: [f64; 4],
}

/// Every line of the drawing `text` holds, in its order.
fn lines(text: &str) -> Result<String, Refusal> {
    let invalid = |why: serde_json::Error| Refusal::Invalid(why.to_string());
    let drawing: Drawing = serde_json::from_str(text).map_err(invalid)?;
    let spots: Vec<Spot> = drawing.boxes.iter().map(spot).collect();
    let lines = drawing
        .lines
        .iter()
        .map(|asked| line(&drawing.boxes, &spots, asked))
        .collect::<Result<_, _>>()?;
    serde_json::to_string(&Drawn { lines }).map_err(invalid)
}

const fn spot(boxed: &Boxed) -> Spot {
    Spot {
        x: boxed.x,
        y: boxed.y,
        half_width: boxed.half_width,
        half_height: boxed.half_height,
        outside: boxed.outside,
    }
}

fn line(boxes: &[Boxed], spots: &[Spot], asked: &Asked) -> Result<Line, Refusal> {
    let end = |at: usize| {
        spots.get(at).ok_or_else(|| {
            Refusal::Invalid(format!(
                "a line ends at box {at}, and the drawing has {}",
                spots.len()
            ))
        })
    };
    let (from, to) = (end(asked.from)?, end(asked.to)?);
    let drawn = match asked.way {
        Way::Straight => DrawnLine::straight(from, to),
        Way::Down => DrawnLine::down(from, to),
        Way::Around => {
            let others: Vec<Spot> = boxes
                .iter()
                .zip(spots)
                .enumerate()
                .filter(|(at, (boxed, _))| !boxed.crossed && *at != asked.from && *at != asked.to)
                .map(|(_, (_, spot))| *spot)
                .collect();
            DrawnLine::new(from, to, &others)
        }
    };
    Ok(Line {
        path: drawn.path(),
        points: asked.at.iter().map(|along| drawn.at(*along)).collect(),
        reach: drawn.reach(),
    })
}

/// `xmip_drawn_lines_v1`: every line of one drawing, drawn.
///
/// # Safety
/// As the header states: both texts readable, `out` room for `cap` bytes,
/// `out_len` writable.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn xmip_drawn_lines_v1(
    input: Str<'_>,
    argument: Str<'_>,
    out: *mut u8,
    cap: usize,
    out_len: *mut usize,
) -> i32 {
    // SAFETY: the caller upholds the header's contract, passed on whole.
    unsafe { answer(input, argument, out, cap, out_len, |text, _| lines(text)) }
}

#[cfg(test)]
mod tests {
    use super::*;
    use abi::ffi::status;
    use abi::operate::design::DesignFn;
    use serde_json::{Value, json};

    fn drawn(drawing: &Value) -> (i32, String) {
        const EXPORT: DesignFn = xmip_drawn_lines_v1;
        let text = drawing.to_string();
        let mut out = vec![0_u8; 4096];
        let mut len = 0_usize;
        // SAFETY: two borrowed texts, a buffer of its stated room and a
        // writable length, as the header requires.
        let code = unsafe {
            EXPORT(
                Str::new(&text),
                Str::empty(),
                out.as_mut_ptr(),
                out.len(),
                &raw mut len,
            )
        };
        out.truncate(len);
        (code, String::from_utf8(out).expect("UTF-8"))
    }

    #[test]
    fn every_line_of_a_drawing_is_drawn_by_the_one_rule() {
        let standing = json!({ "x": 200, "y": 0 });
        let crossed = json!({ "x": 200, "y": 0, "crossed": true });
        let ends = [json!({ "x": 0, "y": 0 }), json!({ "x": 400, "y": 0 })];
        let asked = json!([
            { "from": 0, "to": 1, "at": [0.0, 0.5, 1.0] },
            { "from": 0, "to": 1, "way": "straight" },
        ]);
        let [first, second] = &ends;

        let (code, clear) = drawn(&json!({ "boxes": [first, second, crossed], "lines": asked }));
        assert_eq!(code, status::OK, "{clear}");
        let clear: Value = serde_json::from_str(&clear).expect("JSON");
        assert_eq!(clear["lines"][0]["path"], "M 60 0 C 200 0 200 0 340 0");
        assert_eq!(
            clear["lines"][0]["points"],
            json!([[60.0, 0.0], [200.0, 0.0], [340.0, 0.0]])
        );
        assert_eq!(clear["lines"][0]["reach"], json!([60.0, 0.0, 340.0, 0.0]));

        let (code, round) = drawn(&json!({ "boxes": [first, second, standing], "lines": asked }));
        assert_eq!(code, status::OK, "{round}");
        let round: Value = serde_json::from_str(&round).expect("JSON");
        let path = round["lines"][0]["path"].as_str().expect("a path");
        assert!(path.contains(" Q "), "{path}");
        assert_eq!(round["lines"][1]["path"], "M 60 0 L 340 0");
    }

    #[test]
    fn a_line_to_a_box_that_is_not_there_and_a_stranger_s_key_are_refused() {
        let one = json!([{ "x": 0, "y": 0 }]);
        let (code, why) = drawn(&json!({ "boxes": one, "lines": [{ "from": 0, "to": 7 }] }));
        assert_eq!(code, status::INVALID);
        assert!(why.contains("box 7"), "{why}");
        let (code, why) = drawn(&json!({ "boxes": one, "lines": [], "colour": 1 }));
        assert_eq!(code, status::INVALID);
        assert!(why.contains("colour"), "{why}");
    }
}
