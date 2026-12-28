//! One question asked of a node for everybody who asks it at once: whoever
//! comes first asks, holding no lock, and those who come meanwhile share
//! the next asking, one between them all, however it ends. An answer is
//! never older than the question it answers: one under way as a question
//! came may have been read before what the question is about.

use std::sync::Mutex;

use xcore::lock::Locked;
use xcore::wake::Wake;

/// The asking of one node.
pub(super) struct Flight<T> {
    state: Mutex<State<T>>,
    landed: Wake,
}

struct State<T> {
    /// How many askings began; the newest's number.
    begun: u64,
    under_way: bool,
    /// How many wait for an asking.
    waiting: usize,
    /// The number of the last asking that landed and what it answered, kept
    /// while somebody waits.
    last: Option<(u64, T)>,
}

/// The asking under way ended, however it did, and who waits woken.
struct Landing<'a, T>(&'a Flight<T>);

impl<T> Drop for Landing<'_, T> {
    fn drop(&mut self) {
        self.0.state.locked().under_way = false;
        self.0.landed.notify_all();
    }
}

impl<T> Default for Flight<T> {
    fn default() -> Self {
        Self {
            state: Mutex::new(State {
                begun: 0,
                under_way: false,
                waiting: 0,
                last: None,
            }),
            landed: Wake::new(),
        }
    }
}

impl<T: Clone> Flight<T> {
    /// What `held` holds already, else what an asking begun after this
    /// question answers: `ask`, by this caller or by another that waited
    /// with it. `held` is asked under the flight's lock, so it asks nobody.
    pub(super) fn answer(&self, held: impl Fn() -> Option<T>, ask: impl FnOnce() -> T) -> T {
        let mut state = self.state.locked();
        // The one under way began before this question.
        let mine = state.begun + 1;
        state.waiting += 1;
        let ready = loop {
            if let Some(ready) = held() {
                break Some(ready);
            }
            if let Some((_, answer)) = state.last.as_ref().filter(|(number, _)| *number >= mine) {
                break Some(answer.clone());
            }
            if !state.under_way {
                break None;
            }
            state = self.landed.wait(&self.state, state);
        };
        state.waiting -= 1;
        if let Some(ready) = ready {
            if state.waiting == 0 {
                state.last = None;
            }
            return ready;
        }
        state.begun += 1;
        state.under_way = true;
        let number = state.begun;
        drop(state);

        let landing = Landing(self);
        let answer = ask();
        let mut state = self.state.locked();
        state.last = (state.waiting > 0).then(|| (number, answer.clone()));
        drop(state);
        drop(landing);
        answer
    }
}

#[cfg(test)]
mod tests {
    use std::sync::atomic::{AtomicU64, Ordering};
    use std::sync::mpsc::channel;

    use super::*;

    #[test]
    fn a_slow_asking_holds_up_no_answer_held_and_those_who_wait_share_the_next() {
        let flight = Flight::default();
        let asked = AtomicU64::new(0);
        let ask = || asked.fetch_add(1, Ordering::SeqCst) + 1;
        let (asks, first_asks) = channel();
        let (go, let_go) = channel::<()>();
        let (looked, looks) = channel();
        let (flight, ask) = (&flight, &ask);
        std::thread::scope(|scope| {
            let first = scope.spawn(move || {
                let slow = || {
                    asks.send(()).expect("told");
                    let_go.recv().expect("let go");
                    ask()
                };
                flight.answer(|| None, slow)
            });
            first_asks.recv().expect("the first asks");
            // What is held is answered while the node is asked.
            assert_eq!(flight.answer(|| Some(7), ask), 7);
            let waiting: Vec<_> = (0..3)
                .map(|_| {
                    let looked = looked.clone();
                    scope.spawn(move || {
                        // Said under the flight's lock: it waits before the
                        // first can land.
                        let held = move || looked.send(()).err().map(|_| 0);
                        flight.answer(held, ask)
                    })
                })
                .collect();
            for _ in 0..3 {
                looks.recv().expect("one waits");
            }
            go.send(()).expect("told");
            assert_eq!(first.join().expect("answered"), 1);
            for each in waiting {
                assert_eq!(each.join().expect("answered"), 2, "one asking for them all");
            }
        });
        assert_eq!(asked.load(Ordering::SeqCst), 2);
        assert_eq!(flight.state.locked().last, None, "nothing kept for nobody");
    }
}
