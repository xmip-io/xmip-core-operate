//! A snapshot surface's follow: told at once, then each replacement, and
//! told of a directory made after the follow began.

use abi::ffi::status;
use abi::operate::surface::Surface as Handle;
use file::temporary::Folder;

use std::time::{Duration, Instant};

use super::super::{xmip_surface_free_v1, xmip_surface_wait_v1, xmip_surface_wake_v1};
use super::{published, snapshot_over};

#[test]
fn a_follow_tells_at_once_then_each_replacement() {
    let folder = Folder::new("operate-surface-follow");
    let path = published(&folder, "follow", "first");
    let surface = snapshot_over(&path);
    let (mut told, mut revision) = (0_u64, 0_u64);
    // SAFETY: a live surface and writable answers.
    let waited =
        unsafe { xmip_surface_wait_v1(surface, 0, 5_000, &raw mut told, &raw mut revision) };
    assert_eq!(waited, status::OK);
    assert_eq!(told, 1, "told once at once");

    let next = folder.join("next.xmip");
    std::fs::copy(published(&folder, "follow-next", "second"), &next)
        .expect("the next publication should be copied");
    std::fs::rename(&next, &path).expect("the publication should be replaced");
    // SAFETY: as above.
    let waited =
        unsafe { xmip_surface_wait_v1(surface, 1, 5_000, &raw mut told, &raw mut revision) };
    assert_eq!(waited, status::OK);
    assert!(told >= 2, "the replacement is told: {told}");

    // SAFETY: a handle this section handed out, freed once.
    unsafe { xmip_surface_free_v1(surface) };
}

#[test]
fn a_wake_ends_the_wait_under_way_or_the_next_with_nothing_told() {
    const LONG: u32 = 10_000;
    let folder = Folder::new("operate-surface-woken");
    let surface = snapshot_over(&published(&folder, "woken", "first"));
    let (mut told, mut revision) = (0_u64, 0_u64);
    // SAFETY: a live surface and writable answers.
    unsafe { xmip_surface_wait_v1(surface, 0, LONG, &raw mut told, &raw mut revision) };
    let seen = told;

    // Before the wait: the next one ends at once, and the one after waits.
    // SAFETY: a live surface.
    assert_eq!(unsafe { xmip_surface_wake_v1(surface) }, status::OK);
    let began = Instant::now();
    // SAFETY: as above.
    unsafe { xmip_surface_wait_v1(surface, seen, LONG, &raw mut told, &raw mut revision) };
    assert!(began.elapsed() < Duration::from_secs(1));
    assert_eq!(told, seen, "nothing was told");
    let began = Instant::now();
    // SAFETY: as above.
    unsafe { xmip_surface_wait_v1(surface, seen, 20, &raw mut told, &raw mut revision) };
    assert!(began.elapsed() >= Duration::from_millis(20), "one wait");

    // While it waits.
    let address = surface.expose_provenance();
    let waking = std::thread::spawn(move || {
        std::thread::sleep(Duration::from_millis(20));
        let surface = std::ptr::with_exposed_provenance::<Handle>(address);
        // SAFETY: a live surface: the test joins this thread before it frees it.
        unsafe { xmip_surface_wake_v1(surface) }
    });
    let began = Instant::now();
    // SAFETY: as above.
    unsafe { xmip_surface_wait_v1(surface, seen, LONG, &raw mut told, &raw mut revision) };
    assert!(began.elapsed() < Duration::from_secs(1));
    assert_eq!(waking.join().expect("woken"), status::OK);

    // SAFETY: a handle this section handed out, freed once.
    unsafe { xmip_surface_free_v1(surface) };
}

#[test]
fn a_follow_begun_before_its_directory_is_made_tells_once_it_is() {
    // The publications copied in are written apart, outside the folder
    // followed.
    let sources = Folder::new("operate-surface-sources");
    let place = Folder::new("operate-surface-arrival");
    let directory = place.join("not").join("made");
    let path = directory.join("snapshot.xmip");
    let surface = snapshot_over(&path);
    let (mut told, mut revision) = (0_u64, 0_u64);
    // SAFETY: a live surface and writable answers.
    let waited =
        unsafe { xmip_surface_wait_v1(surface, 0, 5_000, &raw mut told, &raw mut revision) };
    assert_eq!(waited, status::OK);
    assert_eq!(told, 1, "told at once that nothing is there");

    std::fs::create_dir_all(&directory).expect("the folder should be made");
    std::fs::copy(published(&sources, "arrival", "first"), &path)
        .expect("the publication should land");
    let mut seen = told;
    // SAFETY: as above.
    let waited =
        unsafe { xmip_surface_wait_v1(surface, seen, 5_000, &raw mut told, &raw mut revision) };
    assert_eq!(waited, status::OK);
    assert!(told > seen, "the arrival is told: {told}");

    // A replacement after it is told as any follow tells one; the arrival
    // may have been told twice, the folder's and the file's.
    // SAFETY: as above.
    unsafe { xmip_surface_wait_v1(surface, told, 300, &raw mut told, &raw mut revision) };
    seen = told;
    let next = directory.join("snapshot.xmip.next");
    let second = published(&sources, "arrival-next", "second");
    std::fs::copy(&second, &next).expect("the next publication should be copied");
    std::fs::rename(&next, &path).expect("the publication should be replaced");
    // SAFETY: as above.
    let waited =
        unsafe { xmip_surface_wait_v1(surface, seen, 5_000, &raw mut told, &raw mut revision) };
    assert_eq!(waited, status::OK);
    assert!(told > seen, "the replacement is told: {told}");

    // A publication again, byte for byte the last: the copy keeps its
    // write time and length, and Windows gives the name's creation time
    // back to it, yet it is another file, and a node's build tells it. A
    // remote build watches no directory and tells files apart by their
    // stamp alone.
    #[cfg(feature = "node")]
    {
        seen = told;
        std::fs::copy(&second, &next).expect("the publication again should be copied");
        std::fs::rename(&next, &path).expect("the publication should be replaced");
        // SAFETY: as above.
        let waited =
            unsafe { xmip_surface_wait_v1(surface, seen, 5_000, &raw mut told, &raw mut revision) };
        assert_eq!(waited, status::OK);
        assert!(told > seen, "the same publication again is told: {told}");
    }

    // SAFETY: a handle this section handed out, freed once.
    unsafe { xmip_surface_free_v1(surface) };
}
