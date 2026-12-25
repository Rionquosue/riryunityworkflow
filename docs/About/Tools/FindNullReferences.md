# Find Null References

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Menu bar | Tools > RiryTools > Debug Tools > Find Null References | |
| Main Menu | Debug Tools | Find Null References |

## 2. Brief description

Shows where the Console's NullReferenceExceptions come from and the empty or missing references involved.

## 3. What the tool can be used for

- Tracking down the scene objects and script lines behind NullReferenceException errors.

## 4. How the tool behaves

- Reads the Console entries that contain the word NullReferenceException, as far as the Console's filters show them, and gives the first project or package file and line in each. UnassignedReferenceException, MissingReferenceException and MissingComponentException are not read.
- Lists empty or missing references on the scene components whose type is an argument of a method in the error's stack trace. The component that threw is not looked at.
- If no error gives such a reference, it scans all open scenes for missing references, null fields and missing scripts. Empty references are not listed then. An open prefab (Prefab Mode) and DontDestroyOnLoad objects are not scanned.
- Runs once and shows the results in a popup, as text to copy. They are lost when scripts reload.

## 5. Flow chart

```mermaid
flowchart TD
    A[Run] --> B[Read Console NullReferenceException entries]
    B --> C{Any?}
    C -- Yes --> D[File and line for each, references on the components involved]
    C -- No --> E[Scan open scenes: missing references, null fields, missing scripts]
    D --> G{Any reference found?}
    G -- Yes --> F[Results popup]
    G -- No --> E
    E --> F
```

## 6. References

- Unity's Console log entries and `SerializedObject` reference checks.
