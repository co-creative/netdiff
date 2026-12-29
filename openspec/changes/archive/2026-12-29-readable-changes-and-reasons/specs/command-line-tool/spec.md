## ADDED Requirements

### Requirement: Revise with a reason
`netdiff revise` SHALL read the intents from the same JSON as the edits and follow the rules of the MCP tool. `netdiff show`
SHALL list the earlier reasons of an intent, also in its JSON.

#### Scenario: Show what the reason was
- **WHEN** the reason of `i2` was replaced once and `netdiff show --json` is run
- **THEN** `i2` has the new description and one earlier reason
