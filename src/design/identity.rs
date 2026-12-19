//! Central Party identity administration. The designer sends typed values;
//! this module writes TOML and keeps identity rules in configure.

use serde::{Deserialize, Serialize};
use toml_edit::{InlineTable, Table, Value, value};

use crate::Refusal;
use crate::design::view_edit::{add_entry, walk};

#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct Edit {
    pub party: String,
    pub mechanism: String,
    pub purpose: String,
    pub value: String,
    #[serde(default)]
    pub secret: Option<String>,
    #[serde(default)]
    pub index: Option<usize>,
}

pub(crate) fn apply(root: &mut Table, edit: &Edit) -> Result<(), Refusal> {
    let purpose = configure::party::PURPOSES
        .into_iter()
        .find(|purpose| purpose.word() == edit.purpose)
        .ok_or("an identity direction is receive, send or both")?;
    if edit.party.trim().is_empty()
        || edit.mechanism.trim().is_empty()
        || edit.value.trim().is_empty()
    {
        return Err("a Party identity requires its Party, mechanism and value".into());
    }
    let secret = edit
        .secret
        .as_deref()
        .filter(|name| !name.trim().is_empty());
    if purpose.needs_secret() && secret.is_none() {
        return Err("an outgoing identity names its centrally stored secret".into());
    }
    let section = ["parties".to_string(), edit.party.clone()];
    if walk(root, &section, false).is_err() {
        if edit.index.is_some() {
            return Err("the Party being edited no longer exists".into());
        }
        let party = add_entry(root, &["parties".to_string()], &edit.party)?;
        party.insert("id", value(configure::party::mint().to_string()));
        party.insert("identities", value(toml_edit::Array::new()));
    }
    let party = walk(root, &section, false)?;
    let mut identity = InlineTable::new();
    identity.insert("mechanism", Value::from(edit.mechanism.as_str()));
    identity.insert("purpose", Value::from(purpose.word()));
    identity.insert("value", Value::from(edit.value.as_str()));
    if let Some(secret) = secret {
        identity.insert("secret", Value::from(secret));
    }
    let identities = party
        .entry("identities")
        .or_insert_with(|| value(toml_edit::Array::new()))
        .as_array_mut()
        .ok_or("a Party's identities are an array")?;
    if let Some(index) = edit.index {
        let existing = identities
            .get_mut(index)
            .ok_or("the identity being edited no longer exists")?;
        *existing = Value::InlineTable(identity);
    } else {
        identities.push(identity);
    }
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::design::{view_edit, views};

    #[test]
    fn the_central_identity_is_edited_without_copying_credentials_to_artifacts() {
        let (source, _, _) = views::tests::written();
        let mut edit = Edit {
            party: "Shared Party".to_string(),
            mechanism: "mutual-tls".to_string(),
            purpose: "both".to_string(),
            value: "CN=shared \"identity\"".to_string(),
            secret: Some("central-certificate".to_string()),
            index: None,
        };
        let changed = view_edit::apply(
            &source,
            &view_edit::ClusterEdit::PartyIdentity(edit.clone()),
        )
        .expect("a central identity is added");
        let read = configure::party::parties(&changed).expect("Party reads");
        let party = read
            .iter()
            .find(|party| party.name == edit.party)
            .expect("the Party");
        assert_eq!(party.identities[0].purpose.word(), "both");
        assert_eq!(party.identities[0].value, edit.value);
        assert_eq!(
            party.identities[0].secret.as_deref(),
            Some("central-certificate")
        );
        edit.index = Some(0);
        edit.purpose = "receive".to_string();
        let changed = view_edit::apply(
            &changed,
            &view_edit::ClusterEdit::PartyIdentity(edit.clone()),
        )
        .expect("an identity is changed in place");
        let read = configure::party::parties(&changed).expect("Party reads");
        let party = read
            .iter()
            .find(|party| party.name == edit.party)
            .expect("the Party");
        assert_eq!(party.identities.len(), 1);
        assert_eq!(party.identities[0].purpose.word(), "receive");
        edit.purpose = "send".to_string();
        edit.secret = None;
        assert!(view_edit::apply(&changed, &view_edit::ClusterEdit::PartyIdentity(edit)).is_err());
    }
}
