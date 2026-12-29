//! An entry of the cluster's file, found by the path an edit names it by,
//! added and removed.

use toml_edit::{ArrayOfTables, Item, Table, value};

use crate::Refusal;
use crate::design::field::NAMED_BY;

/// The table at `section`: a key steps into a table, and into a list of
/// tables together with the next step, the entry's name. With `create`, a
/// table missing on the way is added; an entry never is.
pub(crate) fn walk<'t>(
    mut table: &'t mut Table,
    section: &[String],
    create: bool,
) -> Result<&'t mut Table, Refusal> {
    let mut steps = section.iter();
    while let Some(key) = steps.next() {
        if create && !table.contains_key(key) {
            table.insert(key, Item::Table(Table::new()));
        }
        let item = table
            .get_mut(key)
            .ok_or_else(|| Refusal::NotFound(format!("there is no [{}]", section.join("."))))?;
        table = match item {
            Item::Table(inner) => inner,
            Item::ArrayOfTables(entries) => {
                let name = steps
                    .next()
                    .ok_or_else(|| format!("[[{key}]] is a list; name its entry"))?;
                entries
                    .iter_mut()
                    .find(|entry| named(entry) == *name)
                    .ok_or_else(|| Refusal::NotFound(format!("[[{key}]] has no entry '{name}'")))?
            }
            _ => {
                return Err(
                    format!("{key} is written inline; the designer edits it as a [table]").into(),
                );
            }
        };
    }
    Ok(table)
}

pub(crate) fn add_entry<'t>(
    root: &'t mut Table,
    section: &[String],
    name: &str,
) -> Result<&'t mut Table, Refusal> {
    let (list, path) = section.split_last().ok_or("an entry is added to a list")?;
    if name.trim().is_empty() {
        return Err("an entry requires a name".into());
    }
    let entries = walk(root, path, true)?
        .entry(list)
        .or_insert_with(|| Item::ArrayOfTables(ArrayOfTables::new()))
        .as_array_of_tables_mut()
        .ok_or_else(|| format!("{list} is not a list of tables"))?;
    if entries.iter().any(|entry| named(entry) == name) {
        return Err(format!("[[{list}]] already has an entry '{name}'").into());
    }
    let mut table = Table::new();
    table.decor_mut().set_prefix("\n");
    // A Subscription is named by its id, everything else by its name.
    let key = if list == "subscriptions" {
        "id"
    } else {
        "name"
    };
    table[key] = value(name);
    entries.push(table);
    let added = entries.len() - 1;
    entries
        .get_mut(added)
        .ok_or_else(|| Refusal::Internal(format!("{list} lost what was added")))
}

pub(crate) fn remove_entry(root: &mut Table, section: &[String]) -> Result<(), Refusal> {
    let (last, path) = section.split_last().ok_or("name what to remove")?;
    if let Some((list, parent)) = path.split_last()
        && let Ok(holder) = walk(root, parent, false)
        && let Some(entries) = holder.get_mut(list).and_then(Item::as_array_of_tables_mut)
    {
        let index = entries
            .iter()
            .position(|entry| named(entry) == *last)
            .ok_or_else(|| Refusal::NotFound(format!("[[{list}]] has no entry '{last}'")))?;
        entries.remove(index);
        if entries.is_empty() {
            holder.remove(list);
        }
        return Ok(());
    }
    walk(root, path, false)?
        .remove(last)
        .map(|_| ())
        .ok_or_else(|| Refusal::NotFound(format!("there is no [{}]", section.join("."))))
}

pub(super) fn named(entry: &Table) -> &str {
    NAMED_BY
        .iter()
        .find_map(|key| entry.get(key).and_then(Item::as_str))
        .unwrap_or_default()
}
