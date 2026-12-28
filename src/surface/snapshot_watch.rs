//! A snapshot followed as its publisher replaces it: told by the operating
//! system each time the file's directory changes (`runtime::directory_watch`),
//! never by looking again and again (ADR-0052, amendment 2026-09-15). A
//! publication whose directory is not made yet is said so at once, and
//! followed from the moment it is. Every wait is a wait on the follow's
//! stop, which a raise ends at once and a notice wakes.

use std::path::Path;
use std::sync::Arc;
use std::sync::atomic::{AtomicBool, Ordering};
use std::time::Duration;

use xcore::wake::Revision;

use crate::surface::snapshot::{Reread, SnapshotSurface};
use crate::surface::{OperatorSurface, REST, SurfaceChange, stopped};

/// How often a follow the operating system tells nothing looks again: where
/// it watches no directory, and where another program holds the file.
const TURN: Duration = Duration::from_millis(100);

/// How long a notice waits for the others one replacement makes.
const SETTLE: Duration = Duration::from_millis(25);

/// Follow `surface` until `stop` is raised, telling `each` at once and then
/// each time its publication changes.
pub(crate) fn watch(
    surface: &SnapshotSurface,
    stop: &Arc<Revision>,
    each: &mut dyn FnMut(&SurfaceChange),
) {
    let full = std::path::absolute(surface.path()).unwrap_or_else(|_| surface.path().into());
    let directory = full.parent().unwrap_or(full.as_path());
    let waited = !directory.is_dir();
    let mut announced = 0;

    if waited {
        each(&told(0, surface));
        if !arrived(directory, stop) {
            return;
        }
    }

    let notice = Arc::new(AtomicBool::new(false));
    // Held to the end of the follow: dropping it ends the operating
    // system's watch.
    let watch = watched(directory, &notice, stop);
    let polling = watch.is_none();

    // One that cannot be read is read again as the operating system tells
    // of its next change; one another program holds is asked for each turn,
    // since nobody is told as it is let go.
    let mut held = surface.reread() == Reread::Held;

    if waited {
        announced += 1;
    }
    // What the first telling tells, held so the next is told only where
    // another was read: held, never an address an index freed may share.
    let mut last = surface.index();
    each(&told(announced, surface));

    while let Some(()) = next(stop, &notice, polling || held) {
        if stop.wait(0, SETTLE) > 0 {
            return;
        }
        notice.store(false, Ordering::Release);

        let read = surface.reread();
        held = read == Reread::Held;
        if read != Reread::Current {
            continue;
        }

        let now = surface.index();
        if Arc::ptr_eq(&now, &last) {
            continue;
        }
        last = now;
        announced += 1;
        each(&told(announced, surface));
    }
}

fn told(revision: u64, surface: &SnapshotSurface) -> SurfaceChange {
    SurfaceChange {
        revision,
        source: surface.source(),
    }
}

// The next notice — each turn, where the operating system tells nothing
// and the follow looks — or `None` once `stop` is raised. The wait is on
// the stop itself: a raise ends it at once, and a notice wakes it.
fn next(stop: &Revision, notice: &AtomicBool, polling: bool) -> Option<()> {
    let within = if polling { TURN } else { REST };
    loop {
        if stop.wait_unless(0, within, || notice.load(Ordering::Acquire)) > 0 {
            return None;
        }
        if polling || notice.swap(false, Ordering::AcqRel) {
            return Some(());
        }
    }
}

cfg_select! {
    feature = "node" => {
        // The operating system's watch of `directory`, telling `notice` and
        // waking the follow's wait on `stop`; where it will not watch,
        // `None`, and the follow looks each turn. The notice is set before
        // the wake, which takes the stop's lock, so a wait about to begin
        // sees it and a wait begun is woken.
        fn watched(
            directory: &Path,
            notice: &Arc<AtomicBool>,
            stop: &Arc<Revision>,
        ) -> Option<runtime::directory_watch::DirectoryWatch> {
            let (notice, stop) = (Arc::clone(notice), Arc::clone(stop));
            runtime::directory_watch::DirectoryWatch::spawn(directory, move || {
                notice.store(true, Ordering::Release);
                stop.wake();
            })
            .ok()
        }
    }
    _ => {
        // A remote build watches nothing: the follow looks each turn.
        fn watched(
            _directory: &Path,
            _notice: &Arc<AtomicBool>,
            _stop: &Arc<Revision>,
        ) -> Option<()> {
            None
        }
    }
}

// Whether `directory` came to be before `stop` was raised, waiting on the
// nearest folder above it that is.
fn arrived(directory: &Path, stop: &Arc<Revision>) -> bool {
    while !directory.is_dir() {
        if stopped(stop) {
            return false;
        }
        let Some(above) = nearest(directory) else {
            if stop.wait(0, TURN) > 0 {
                return false;
            }
            continue;
        };
        let notice = Arc::new(AtomicBool::new(false));
        // Held for this turn of the wait, and ended with it: the watch tells
        // of a folder made as of a file (`runtime::directory_watch`); where
        // it cannot watch, each turn looks.
        let watch = watched(above, &notice, stop);
        // A folder made while the watch attached was told to nobody: looked
        // for once the watch is there, and waited for only where none was.
        if directory.is_dir() || nearest(directory) != Some(above) {
            continue;
        }
        let _ = next(stop, &notice, watch.is_none());
    }

    true
}

// The nearest folder above `directory` that is there.
fn nearest(directory: &Path) -> Option<&Path> {
    directory.ancestors().skip(1).find(|above| above.is_dir())
}

#[cfg(all(test, windows, feature = "node"))]
mod tests {
    use std::fs::OpenOptions;
    use std::os::windows::fs::OpenOptionsExt;
    use std::sync::mpsc::channel;

    use file::temporary::Folder;

    use super::*;

    /// Windows tells nobody as a file held is let go, nothing written.
    #[test]
    fn a_snapshot_another_program_holds_is_read_once_it_is_let_go() {
        const PATIENCE: Duration = Duration::from_secs(10);
        let folder = Folder::new("operate-snapshot-held");
        let path = folder.join("snapshot.xmip");
        std::fs::write(&path, "source = \"one\"\n").expect("it should be written");
        let alone = OpenOptions::new().read(true).share_mode(0).open(&path);
        let holder = alone.expect("it should be held");
        let surface = SnapshotSurface::new(&path, Arc::new(xcore::SystemClock));
        assert_eq!(surface.reread(), Reread::Held);

        let stop = Arc::new(Revision::default());
        let (tell, told) = channel();
        std::thread::scope(|threads| {
            threads.spawn(|| {
                watch(&surface, &stop, &mut |change| {
                    tell.send(change.revision).expect("the test hears");
                });
            });
            assert_eq!(
                told.recv_timeout(PATIENCE),
                Ok(0),
                "said as the follow begins"
            );
            drop(holder);
            assert_eq!(
                told.recv_timeout(PATIENCE),
                Ok(1),
                "read once it was let go"
            );
            stop.raise();
        });
        assert_eq!(surface.reread(), Reread::Current);
    }
}
