//! The crate's timing program (`doc/governance/rust-style.md` section 5c):
//! what an operator surface holds to a time. A plain `cargo test` leaves it
//! out; the landing runs it after every other test of the crate, alone, one
//! test at a time (`cargo test --test measured --all-features --
//! --test-threads=1`), so what is measured is Xmip's work and not its
//! neighbors':
//!
//! - a stop raised alone, as Ctrl+C raises it, ends a watch that waits.
//!   Until 2026-12-28 the watch waited on its node's tellings a second at a
//!   time, and heard its stop up to a second late (open problem 342).

use std::sync::Arc;
use std::sync::mpsc::channel;
use std::time::{Duration, Instant};

use xcore::latency::{PlainWake, spread, woke_beside_a_plain_wake};
use xcore::wake::Revision;
use xmip_core_operate::surface::OperatorSurface;
use xmip_core_operate::surface::listener::ListenerSurface;

/// How many stops are timed.
const STOPS: usize = 25;

/// The wakes a stop makes: the watching thread's, and the stopping one's as
/// it hears that end.
const WOKEN: u32 = 2;

/// The surface follows a node that is not there, and is not ended.
#[test]
fn a_stop_raised_alone_ends_a_watch_that_waits_within_a_millisecond_beyond_its_wakes() {
    let name = format!("xmip-operate-stop-{}", std::process::id());
    let plain = PlainWake::start();
    let (mut took, mut woke) = (Vec::new(), Vec::new());
    for _ in 0..STOPS {
        let clock = Arc::new(xcore::SystemClock);
        let within = Duration::from_millis(100);
        let surface = Arc::new(ListenerSurface::local_within(Some(&name), within, clock));
        let stop = Arc::new(Revision::default());
        let (tell, told) = channel();
        let watching = {
            let (surface, stop) = (Arc::clone(&surface), Arc::clone(&stop));
            std::thread::spawn(move || {
                surface.watch(&stop, &mut |_| tell.send(()).expect("the test hears"));
            })
        };
        // At once, and as the node is found not to be there: the watch then
        // waits for the next telling, tens of seconds away.
        for _ in 0..2 {
            told.recv_timeout(Duration::from_secs(5)).expect("told");
        }
        std::thread::sleep(Duration::from_millis(5));
        let began = Instant::now();
        stop.raise();
        watching.join().expect("the watch ends");
        took.push(began.elapsed());
        woke.push(plain.round().0);
    }
    let what = "a watch, its stop raised";
    let took = spread(what, took).fastest_of_five;
    let usual = spread("a plain wake beside it", woke).fastest_of_five;
    woke_beside_a_plain_wake(what, took, usual, WOKEN);
}
