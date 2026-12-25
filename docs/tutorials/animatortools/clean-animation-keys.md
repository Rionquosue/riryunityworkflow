# Tutorial: Clean Animation Keys

Remove the blank shapekey and static bone keys that some exporters write for
every bone and shapekey.

## 1. Open the window with your animations

Select the `.anim` files in the Project window, right-click, and choose
**RiryTools > Animator Tools > Clean Animation Keys**. They appear under **Animations**. You can
also open **Tools > RiryTools > Animator Tools > Clean Animation Keys** and drag clips one at a
time into the empty row, or click **Clean Keys** in the Animation window. The list
holds up to 64 animations.

## 2. Protect what must stay

- Type a shapekey or bone name under **Whitelist** and pick a suggestion, or
  click **Add**.
- Or click **Whitelist** beside an animation, tick the keys to keep (only keys
  that would be removed are listed), and click **APPLY**.

## 3. Choose the keep rules

Leave the four **Keep** checkboxes on to keep what moves by 0.001 or more. Turn
one off to remove those curves too. A bone held in one pose, or hidden with scale
0, doesn't move: whitelist it to keep it. Open **Preview** to see what would be
removed.

## 4. Clean

Click **Clean**. The summary shows how many curves were removed. **Edit > Undo**
restores every animation at once; save the project to write them back to disk.
