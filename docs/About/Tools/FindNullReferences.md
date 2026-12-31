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

- Reads the Console's NullReferenceException, UnassignedReferenceException, MissingReferenceException and MissingComponentException errors, also those its Error button or search text hides, and gives the first project or package file and line in each, as a link that opens it. When the file changed since it was compiled, it says so.
- Lists empty or missing references on the component that threw. When the Console doesn't know which one that was, it lists those of every component of that class in the scene. Components whose type is an argument of a method in the stack trace are looked at too.
- If no error gives such a reference, it scans all open scenes, DontDestroyOnLoad and a prefab open in Prefab Mode for missing references and missing scripts, and names what it scanned. Empty references are not listed then. Null fields are only listed in Play Mode.
- Shows the results in a popup, at most 200 per error; clicking one selects its object. **Run again** renews the list and **Copy** copies it as text. Nothing is changed.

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
