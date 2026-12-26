# Find scripts that reference this

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Right Click (hierarchy) | RiryTools > Find scripts that reference this | |
| Menu bar | GameObject > RiryTools > Find scripts that reference this | |

## 2. Brief description

Lists the components in the same avatar that reference the selected object, each as a link that selects that component's object.

## 3. What the tool can be used for

- Finding which constraints, joints, PhysBones, contacts or other components point at a bone or object before moving, renaming or deleting it. Animations that use the object by its path are not found; Animation Path Repair covers those.

## 4. How the tool behaves

- Run from the Hierarchy's right-click **RiryTools > Find scripts that reference this** with objects selected; it opens a popup.
- The search covers every component under the selected object's avatar root (the nearest parent with a VRC Avatar Descriptor, else with an Animator; the top of its hierarchy when it is in no avatar). Other objects in the scene, other avatars, assets and everything that uses the object by name (animation paths, humanoid bones, avatar masks) are not searched. Without a descriptor, a prop's own Animator counts as the root, so references above it are missed.
- A component is listed for each field that points at the selected object itself or one of its components; references to its children are not counted. Transforms, and each component's link to its own object, are left out.
- Each result reads "Component on Object: Field", with the Inspector's field names, a number when the object has several components of that type, the feature for VRCFury and the object's path in the tooltip (also with the referenced component's type when the field points at a component). Clicking it selects that object in the Hierarchy and pings it.
- With several objects selected, each gets its own list; the Hierarchy's right-click then opens one popup per selected object, all with the same lists. The results are worked out when the popup opens and don't follow later changes; **Search again** renews them. When the objects are gone, the popup says so. Nothing is changed.

## 5. Flow chart

```mermaid
flowchart TD
    A[Select objects, right-click > Find scripts that reference this] --> B[Find the avatar root]
    B --> C[Read every object field of every component under it]
    C --> D[Keep fields pointing at the object or its components]
    D --> E[Popup: one link per field]
    E --> F[Click a link: select and ping that component's object]
```

## 6. References

- Unity's `SerializedObject` and `SerializedProperty` for reading the fields.
