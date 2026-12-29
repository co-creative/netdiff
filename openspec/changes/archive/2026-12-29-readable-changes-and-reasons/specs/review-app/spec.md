## ADDED Requirements

### Requirement: Show a changed reason
The page SHALL mark a reason that an answer changed as new until the person has seen it, and SHALL let the person read the
earlier one. A decision on the intent made before the new reason was shown MUST be refused with an explanation.

#### Scenario: An answer with a new reason
- **WHEN** an agent answers a request with new text and a new reason while the page is open
- **THEN** the page shows both, marks them as new, and offers the earlier reason

### Requirement: Compare two files in readable changes
A review made from two files SHALL show a rewritten phrase as one change, and rewritten lines as a change for each line.

#### Scenario: A rewritten sentence
- **WHEN** a person opens a review of two versions in which one sentence is rewritten and a number elsewhere is changed
- **THEN** the page lists two changes
