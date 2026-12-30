using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// IconCap: square PNG icons captured from the Scene View, run through an effect
    /// stack and saved to an export folder; captures can be saved as jobs and remade
    /// with Run. Opened from Tools > RiryTools > General Tools > PopUp Tools > IconCap and the Main Menu's General Tools > PopUp Tools sub-tab (in its own window).
    /// The live preview renders only while the window is shown: it is requested when the
    /// window draws and rendered on the next editor update (Watch).
    /// </summary>
    internal sealed partial class IconCapWindow : RiryToolUndoWindow
    {
        private const float WideWidth = 640f;
        // Narrower windows than these put a row's parts on two lines (each is the row's width plus a buffer).
        private const float PrefixSuffixRow = 460f;
        private const float JobRow = 440f;
        private const float RestoreRow = 420f;
        // A row's fixed space besides its contents: the scroll bar and the window margins.
        private const float RowMargin = 40f;
        private const float PreviewMaxSide = 512f;
        private const int PreviewMaxPixels = 1024;
        private const double PreviewInterval = 0.1;
        private const float SmallThumbnail = 64f;
        private const float LargeThumbnail = 128f;
        private static readonly string[] FovNames = { "Scene View", "Custom", "35mm", "50mm", "85mm" };
        private static readonly string[] BackgroundNames = { "Transparent", "Opaque", "Transparent with background" };
        private static readonly GUIContent[] LightingNames = { new GUIContent("Scene"), new GUIContent("HDRI"), new GUIContent("Flat (unlit)") };

        [SerializeField] private IconCapSettings settings = new IconCapSettings();
        [SerializeField] private bool onlySelected;
        [SerializeField] private List<SkinnedMeshRenderer> slots = new List<SkinnedMeshRenderer>();
        [SerializeField] private GameObject isolated;
        [SerializeField] private string exportFolder = "Assets";
        [SerializeField] private List<IconCapEntry> session = new List<IconCapEntry>();
        [SerializeField] private int latest = -1;
        [SerializeField] private string lastSavedPath = "";
        [SerializeField] private IconCapEntry lastCapture;
        [SerializeField] private IconCapEntry lastSave;
        [SerializeField] private IconGenerator throughGenerator;
        [SerializeField] private IconGenerator generator;
        [SerializeField] private bool largePreviews;
        [SerializeField] private int jobChoice;
        [SerializeField] private string presetName = "";
        [SerializeField] private bool foldEffects = true;
        [SerializeField] private bool foldObjects = true;
        [SerializeField] private bool foldCamera;
        [SerializeField] private bool foldBackground;
        [SerializeField] private bool foldRestore;
        [SerializeField] private bool foldGenerator;
        [SerializeField] private bool foldGeneratorStack;
        [SerializeField] private bool foldJobs;
        [SerializeField] private Vector2 scroll;

        [NonSerialized] private IconCapEffectStackGUI captureStack;
        [NonSerialized] private IconCapEffectStackGUI generatorStack;
        [NonSerialized] private RenderTexture preview;
        [NonSerialized] private string previewProblem;
        [NonSerialized] private readonly HashSet<string> loggedPreviewProblems = new HashSet<string>();
        [NonSerialized] private int previewRequest;
        [NonSerialized] private string previewKey;
        [NonSerialized] private bool previewVisible;

        private void InvalidatePreview(ref ObjectChangeEventStream changes)
        {
            previewKey = null;
            Repaint();
        }
        [NonSerialized] private double previewTime;
        [NonSerialized] private Vector3 viewPosition;
        [NonSerialized] private Quaternion viewRotation;
        [NonSerialized] private readonly List<RenderTexture> generatorPreviews = new List<RenderTexture>();
        [NonSerialized] private string generatorPreviewKey;
        [NonSerialized] private int generatorRequest;
        [NonSerialized] private List<string> presetNames;
        [NonSerialized] private List<string> jobFolders;
        [NonSerialized] private readonly Dictionary<string, IconCapJobFile> jobFiles = new Dictionary<string, IconCapJobFile>();
        [NonSerialized] private readonly HashSet<string> openJobs = new HashSet<string>();

        internal static void Open()
        {
            IconCapWindow window = GetWindow<IconCapWindow>("IconCap");
            window.minSize = new Vector2(360f, 420f);
            window.Show();
        }

        /// <summary>The Main Menu's General Tools > PopUp Tools sub-tab: IconCap in its own floating window.</summary>
        internal static void OpenPopup()
        {
            IconCapWindow window = GetWindow<IconCapWindow>(true, "IconCap");
            window.minSize = new Vector2(360f, 420f);
            window.Show();
        }

        private const string SettingsUndo = "IconCap settings";

        /// <summary>
        /// The window's state that is not a capture setting. Undo records the whole window, so after any Undo or Redo
        /// these are put back as they were (OnUndoRedo): Ctrl+Z of a setting never brings back old captures, exports,
        /// the export folder, the generator or the other fields.
        /// </summary>
        private sealed class Kept
        {
            public List<IconCapEntry> Session;
            public int Latest, JobChoice;
            public string LastSavedPath, ExportFolder, PresetName;
            public IconCapEntry LastCapture, LastSave;
            public IconGenerator ThroughGenerator, Generator;
            public bool LargePreviews, FoldEffects, FoldObjects, FoldCamera, FoldBackground, FoldRestore,
                FoldGenerator, FoldGeneratorStack, FoldJobs;
            public Vector2 Scroll;
        }

        [NonSerialized] private Kept kept;

        // Called after every draw and every action that changes that state.
        private void Keep()
        {
            kept = new Kept
            {
                Session = session, Latest = latest, JobChoice = jobChoice, LastSavedPath = lastSavedPath, ExportFolder = exportFolder,
                PresetName = presetName, LastCapture = lastCapture, LastSave = lastSave, ThroughGenerator = throughGenerator,
                Generator = generator, LargePreviews = largePreviews, FoldEffects = foldEffects,
                FoldObjects = foldObjects, FoldCamera = foldCamera, FoldBackground = foldBackground,
                FoldRestore = foldRestore, FoldGenerator = foldGenerator, FoldGeneratorStack = foldGeneratorStack, FoldJobs = foldJobs,
                Scroll = scroll
            };
        }

        protected override void OnUndoRedo()
        {
            if (kept != null)
            {
                session = kept.Session;
                latest = kept.Latest;
                jobChoice = kept.JobChoice;
                lastSavedPath = kept.LastSavedPath;
                exportFolder = kept.ExportFolder;
                presetName = kept.PresetName;
                lastCapture = kept.LastCapture;
                lastSave = kept.LastSave;
                throughGenerator = kept.ThroughGenerator;
                generator = kept.Generator;
                largePreviews = kept.LargePreviews;
                foldEffects = kept.FoldEffects;
                foldObjects = kept.FoldObjects;
                foldCamera = kept.FoldCamera;
                foldBackground = kept.FoldBackground;
                foldRestore = kept.FoldRestore;
                foldGenerator = kept.FoldGenerator;
                foldGeneratorStack = kept.FoldGeneratorStack;
                foldJobs = kept.FoldJobs;
                scroll = kept.Scroll;
            }
            Repaint();
        }

        private const string Draft = "Library/RiryIconCap/draft.json";
        [SerializeField] private string savedSettings;

        [Serializable]
        private class CaptureDraft
        {
            public List<IconCapEntry> Entries;
            public IconCapSettings Settings;
            public string Folder;
        }

        public override void SaveChanges()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Draft));
            var data = new CaptureDraft { Entries = session, Settings = settings, Folder = exportFolder };
            string temp = Draft + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(data));
            if (File.Exists(Draft)) File.Replace(temp, Draft, null);
            else File.Move(temp, Draft);
            savedSettings = JsonUtility.ToJson(settings);
            RiryLog.Info(RiryLog.IconCap, "Saved capture draft to " + Draft);
            base.SaveChanges();
        }

        protected override void OnEnable()
        {
            saveChangesMessage = "Save captures and settings as a local draft in Library for the next time IconCap opens?";
            if (string.IsNullOrEmpty(savedSettings))
            {
                if (session.Count == 0 && File.Exists(Draft))
                {
                    var data = JsonUtility.FromJson<CaptureDraft>(File.ReadAllText(Draft));
                    session = data.Entries ?? session;
                    settings = data.Settings ?? settings;
                    exportFolder = data.Folder ?? exportFolder;
                    latest = session.Count - 1;
                }
                savedSettings = JsonUtility.ToJson(settings);
            }
            base.OnEnable();
            Keep();
            EditorApplication.update += Watch;
            ObjectChangeEvents.changesPublished += InvalidatePreview;
            if (slots.TrueForAll(slot => slot == null)) SnapToSelection();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            EditorApplication.update -= Watch;
            ObjectChangeEvents.changesPublished -= InvalidatePreview;
            ReleasePreviews();
            foreach (var entry in session)
            {
                if (entry.Image != null) DestroyImmediate(entry.Image);
                entry.Image = null;
            }
        }

        private void OnSelectionChange()
        {
            if (StopAllToolScripts.Active) return;
            SnapToSelection();
            Repaint();
        }

        private void OnInspectorUpdate()
        {
            if (StopAllToolScripts.Active) return;
            Repaint();
        }

        private void OnFocus()
        {
            if (StopAllToolScripts.Active) return;
            ForgetFiles();
        }

        private void OnProjectChange()
        {
            if (StopAllToolScripts.Active) return;
            ForgetFiles();
        }

        private void ForgetFiles()
        {
            presetNames = null;
            jobFolders = null;
            jobFiles.Clear();
        }

        // ---- Live preview -------------------------------------------------------

        // Renders what the last drawing asked for, at most every PreviewInterval, and
        // repaints when the Scene View camera moves. Nothing is asked for while hidden.
        private void Watch()
        {
            if (StopAllToolScripts.Active) return;
            SceneView view = SceneView.lastActiveSceneView;
            if (view != null && view.camera != null &&
                (view.camera.transform.position != viewPosition || view.camera.transform.rotation != viewRotation))
            {
                viewPosition = view.camera.transform.position;
                viewRotation = view.camera.transform.rotation;
                Repaint();
            }
            if (previewRequest > 0 && EditorApplication.timeSinceStartup - previewTime >= PreviewInterval)
            {
                int side = previewRequest;
                previewRequest = 0;
                previewTime = EditorApplication.timeSinceStartup;
                string key = side + "|" + JsonUtility.ToJson(settings) + "|" + session.Count + "|" + onlySelected +
                    "|" + (isolated != null ? isolated.GetInstanceID() : 0) + "|" + (throughGenerator == null ? "" : EditorJsonUtility.ToJson(throughGenerator));
                if (view != null && view.camera != null)
                    key += "|" + view.camera.worldToCameraMatrix.GetHashCode() + "|" + view.camera.projectionMatrix.GetHashCode();
                foreach (var slot in slots) key += "|" + (slot == null ? 0 : slot.GetInstanceID());
                if (previewVisible && (key != previewKey || EditorApplication.isPlaying || AnimationMode.InAnimationMode()))
                {
                    RenderPreview(side);
                    previewKey = key;
                    Repaint();
                }
            }
            if (generatorRequest > 0)
            {
                int side = generatorRequest;
                generatorRequest = 0;
                RenderGeneratorPreviews(side);
                Repaint();
            }
        }

        private void RenderPreview(int side)
        {
            string problem;
            Camera view = ViewCamera(out problem);
            List<Renderer> targets = problem == null ? CurrentTargets(out problem) : null;
            previewProblem = problem;
            if (targets == null) return;
            IconCapSettings snapshot = Snapshot(view);
            int size = Mathf.Clamp(Mathf.Min(side, snapshot.Size), 16, PreviewMaxPixels);
            RenderTexture previous = RenderTexture.active;
            try
            {
                RenderTexture rendered = IconCapRenderer.Render(snapshot, targets, size, session.Count);
                if (throughGenerator != null)
                {
                    RenderTexture through = IconCapEffects.Apply(rendered, throughGenerator.Stack, session.Count, size / (float)snapshot.Size);
                    RenderTexture.ReleaseTemporary(rendered);
                    rendered = through;
                }
                if (preview == null || preview.width != size)
                {
                    if (preview != null) DestroyImmediate(preview);
                    preview = new RenderTexture(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                    {
                        hideFlags = HideFlags.HideAndDontSave
                    };
                }
                Graphics.Blit(rendered, preview);
                RenderTexture.ReleaseTemporary(rendered);
            }
            catch (Exception exception)
            {
                // The preview redraws constantly: each distinct problem is logged once, with its stack.
                if (exception.Message != previewProblem && loggedPreviewProblems.Add(exception.Message))
                    RiryLog.Exception(RiryLog.IconCap, "The preview could not be rendered", exception);
                previewProblem = exception.Message;
            }
            finally
            {
                RenderTexture.active = previous;
            }
        }

        private void ReleasePreviews()
        {
            if (preview != null) DestroyImmediate(preview);
            preview = null;
            foreach (RenderTexture texture in generatorPreviews)
            {
                if (texture != null) DestroyImmediate(texture);
            }
            generatorPreviews.Clear();
            generatorPreviewKey = null;
        }

        // ---- Drawing --------------------------------------------------------------

        private string GeneratorKey(float thumbnail)
        {
            string key = thumbnail + "|" + EditorJsonUtility.ToJson(generator);
            foreach (var source in generator.Sources)
                if (source?.Texture != null) key += "|" + source.Texture.imageContentsHash;
            var seen = new HashSet<IconGenerator>();
            for (IconGenerator template = generator.Template; template != null && seen.Add(template); template = template.Template)
                key += "|" + EditorJsonUtility.ToJson(template);
            return key;
        }

        private void RenderGeneratorPreviews(int size)
        {
            if (generator == null) return;
            foreach (RenderTexture texture in generatorPreviews)
            {
                if (texture != null) DestroyImmediate(texture);
            }
            generatorPreviews.Clear();
            RenderTexture previous = RenderTexture.active;
            try
            {
                for (int i = 0; i < generator.Sources.Count; i++)
                {
                    Texture2D source = generator.Sources[i] != null ? generator.Sources[i].Texture : null;
                    if (source == null)
                    {
                        generatorPreviews.Add(null);
                        continue;
                    }
                    RenderTexture made = generator.Generate(source, i, size);
                    var kept = new RenderTexture(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                    {
                        hideFlags = HideFlags.HideAndDontSave
                    };
                    Graphics.Blit(made, kept);
                    RenderTexture.ReleaseTemporary(made);
                    generatorPreviews.Add(kept);
                }
            }
            finally
            {
                RenderTexture.active = previous;
            }
            generatorPreviewKey = GeneratorKey(largePreviews ? LargeThumbnail : SmallThumbnail);
        }

        // ---- Capturing and saving -------------------------------------------------

        private static Camera ViewCamera(out string problem)
        {
            SceneView view = SceneView.lastActiveSceneView;
            problem = view == null || view.camera == null ? "Open a Scene View to capture from." : null;
            // A Scene View that has not been drawn since Unity started (its tab behind another) has not placed its camera:
            // it sits at the origin, and capturing from it gave an empty image.
            if (problem == null)
            {
                Vector3 expected = view.pivot - view.rotation * Vector3.forward * view.cameraDistance;
                if ((view.camera.transform.position - expected).sqrMagnitude > 0.0001f * Mathf.Max(1f, expected.sqrMagnitude))
                {
                    problem = "Show the Scene View (click its tab) so IconCap can capture its view.";
                    view.Repaint();
                }
            }
            return problem == null ? view.camera : null;
        }

        // The isolated item was set and is gone. Undo leaves an empty field as a null object with no instance ID.
        private bool IsolatedDeleted
        {
            get { return !ReferenceEquals(isolated, null) && isolated == null && isolated.GetInstanceID() != 0; }
        }

        private List<Renderer> CurrentTargets(out string problem)
        {
            if (IsolatedDeleted)
            {
                problem = "The isolated item was deleted. Clear it or choose another object.";
                return null;
            }
            var selected = new List<Renderer>();
            foreach (SkinnedMeshRenderer slot in slots)
            {
                if (slot != null) selected.Add(slot);
            }
            return IconCapRenderer.Targets(onlySelected, selected, isolated, out problem);
        }

        private IconCapObjects CurrentObjects()
        {
            var objects = new IconCapObjects { OnlySelected = onlySelected, Isolated = SceneObjectId.Of(isolated) };
            foreach (SkinnedMeshRenderer slot in slots)
            {
                if (slot != null) objects.Renderers.Add(SceneObjectId.Of(slot));
            }
            return objects;
        }

        private IconCapSettings Snapshot(Camera view)
        {
            IconCapSettings snapshot = IconCapAssets.Copy(settings);
            snapshot.Camera.TakeView(view);
            return snapshot;
        }

        // The selected object when at most one slot is filled; with more, the slots stay.
        private void SnapToSelection()
        {
            int filled = 0;
            foreach (SkinnedMeshRenderer slot in slots)
            {
                if (slot != null) filled++;
            }
            if (filled > 1) return;
            GameObject active = Selection.activeGameObject;
            if (active == null || EditorUtility.IsPersistent(active)) return;
            SkinnedMeshRenderer renderer = active.GetComponent<SkinnedMeshRenderer>();
            if (renderer == null) renderer = active.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (renderer == null) return;
            slots.RemoveAll(slot => slot == null);
            if (slots.Count == 0) slots.Add(renderer);
            else slots[0] = renderer;
        }

        private string NewName()
        {
            string name = isolated != null ? isolated.name : null;
            if (name == null)
            {
                SkinnedMeshRenderer first = slots.Find(slot => slot != null);
                name = onlySelected && first != null ? first.name : "Icon";
            }
            string file = IconCapFiles.PngName(name);
            for (int number = 2; session.Exists(entry => string.Equals(entry.FileName, file, StringComparison.OrdinalIgnoreCase)); number++)
                file = IconCapFiles.PngName(name + " " + number);
            return file;
        }

        private IconCapEntry Latest()
        {
            return latest >= 0 && latest < session.Count ? session[latest] : null;
        }

        private void Capture()
        {
            string problem;
            Camera view = ViewCamera(out problem);
            List<Renderer> targets = problem == null ? CurrentTargets(out problem) : null;
            if (targets == null)
            {
                RiryLog.Warn(RiryLog.IconCap, "Nothing captured: " + problem);
                EditorUtility.DisplayDialog("IconCap", problem, "OK");
                return;
            }
            if (targets.Exists(renderer => renderer != null && string.IsNullOrEmpty(renderer.gameObject.scene.path)))
                RiryLog.Warn(RiryLog.IconCap, "Save the scene before capturing to reuse these objects in jobs after reload.");
            var entry = new IconCapEntry { TextureIndex = session.Count, HasTextureIndex = true, FileName = NewName(), Settings = Snapshot(view), Objects = CurrentObjects() };
            RenderTexture image = IconCapRenderer.Render(entry.Settings, targets, entry.Settings.Size, session.Count);
            try { entry.Image = IconCapEffects.Read(image); }
            finally { RenderTexture.ReleaseTemporary(image); }
            entry.CaptureKey = System.Guid.NewGuid().ToString("N");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(entry.CachePath));
                File.WriteAllBytes(entry.CachePath, entry.Image.EncodeToPNG());
            }
            catch (Exception error)
            {
                RiryLog.Exception(RiryLog.IconCap, "Could not cache this capture for script reloads", error);
            }
            session.Add(entry);
            hasUnsavedChanges = true;
            latest = session.Count - 1;
            lastCapture = IconCapAssets.Copy(entry);
            RiryLog.Info(RiryLog.IconCap, "Captured " + entry.FileName + " (" + entry.Settings.Size + " px).");
            Keep();
            Repaint();
        }

        // Never substitute a new rendering of the current scene for a captured image.
        private Texture2D ImageOf(IconCapEntry entry, int index)
        {
            if (entry.Image != null) return entry.Image;
            if (System.Guid.TryParseExact(entry.CaptureKey, "N", out _) && File.Exists(entry.CachePath))
            {
                var image = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                if (image.LoadImage(File.ReadAllBytes(entry.CachePath))) return entry.Image = image;
                DestroyImmediate(image);
            }
            EditorUtility.DisplayDialog("IconCap", "Captured pixels unavailable for " + entry.FileName +
                ". Capture it again before exporting.", "OK");
            return null;
        }

        private void SaveAsPng()
        {
            if (Latest() == null) Capture();
            IconCapEntry entry = Latest();
            if (entry == null) return;
            string folder = IconCapFiles.FullPath(exportFolder);
            string path = EditorUtility.SaveFilePanel("Save as PNG", folder, entry.FileName, "png");
            if (string.IsNullOrEmpty(path))
            {
                RiryLog.Info(RiryLog.IconCap, "Save as PNG cancelled; nothing saved.");
                return;
            }
            Save(entry, latest, Path.GetFullPath(path));
        }

        private void SaveAgain()
        {
            IconCapEntry entry = Latest();
            if (entry != null && lastSavedPath.Length > 0) Save(entry, latest, lastSavedPath);
        }

        private void Export(int index)
        {
            if (index < 0 || index >= session.Count) return;
            IconCapEntry entry = session[index];
            string path = Path.Combine(IconCapFiles.FullPath(exportFolder), entry.FileName);
            if (File.Exists(path) && !SamePath(entry.SavedPath, path) &&
                !EditorUtility.DisplayDialog("IconCap", path + " exists. Replace it?", "Replace", "Cancel"))
            {
                RiryLog.Info(RiryLog.IconCap, "Replacement cancelled for " + path);
                return;
            }
            Save(entry, index, path);
        }

        // Writes the entry's image to path; any other entry saved there is no longer exported.
        private void Save(IconCapEntry entry, int index, string path)
        {
            Texture2D image = ImageOf(entry, index);
            if (image == null) return;
            try { IconCapFiles.WritePng(image, path); }
            catch (Exception error)
            {
                RiryLog.Exception(RiryLog.IconCap, "Could not write " + path, error);
                EditorUtility.DisplayDialog("IconCap", "Could not write " + path + "\n" + error.Message, "OK");
                return;
            }
            foreach (IconCapEntry other in session)
            {
                if (other != entry && SamePath(other.SavedPath, path)) other.SavedPath = "";
            }
            entry.SavedPath = path;
            hasUnsavedChanges = true;
            entry.FileName = Path.GetFileName(path);
            RiryLog.Info(RiryLog.IconCap, "Saved " + path + ". Ctrl+Z doesn't undo writing the file.");
            lastSavedPath = path;
            lastSave = IconCapAssets.Copy(entry);
            jobFiles.Clear();
            Keep();
            Repaint();
        }

        private void RemoveAt(int index)
        {
            if (index < 0 || index >= session.Count || session[index].Exported) return;
            string removed = session[index].FileName;
            if (session[index].Image != null) DestroyImmediate(session[index].Image);
            session.RemoveAt(index);
            hasUnsavedChanges = true;
            RiryLog.Info(RiryLog.IconCap, "Removed the capture " + removed + " from this session. Ctrl+Z doesn't bring it back.");
            if (latest == index) latest = session.Count - 1;
            else if (latest > index) latest--;
            Keep();
        }

        private static bool SamePath(string left, string right)
        {
            return !string.IsNullOrEmpty(left) && !string.IsNullOrEmpty(right) &&
                string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);
        }

        // ---- Jobs and presets -----------------------------------------------------

        private IconCapJobFile Jobs(string folder)
        {
            IconCapJobFile file;
            if (!jobFiles.TryGetValue(folder, out file))
            {
                file = IconCapFiles.ReadJobs(folder);
                jobFiles[folder] = file;
            }
            return file;
        }

        // This session's captures saved in the folder, as job entries.
        private List<IconCapEntry> SavedHere(string folder)
        {
            var saved = new List<IconCapEntry>();
            foreach (IconCapEntry entry in session)
            {
                if (!entry.Exported || !SamePath(Path.GetDirectoryName(entry.SavedPath), folder)) continue;
                IconCapEntry copy = IconCapAssets.Copy(entry);
                copy.SavedPath = "";
                saved.Add(copy);
            }
            return saved;
        }

        private void AddToJob(string folder, IconCapJobFile file, IconCapJob job)
        {
            foreach (IconCapEntry entry in SavedHere(folder))
            {
                job.Entries.RemoveAll(other => string.Equals(other.FileName, entry.FileName, StringComparison.OrdinalIgnoreCase));
                job.Entries.Add(entry);
            }
            try { IconCapFiles.WriteJobs(folder, file); }
            catch (Exception error)
            {
                ForgetFiles();
                RiryLog.Exception(RiryLog.IconCap, "Could not save jobs in " + folder, error);
                EditorUtility.DisplayDialog("IconCap", error.Message, "OK");
                return;
            }
            RiryLog.Info(RiryLog.IconCap, "Added this session's saved icons in " + folder + " to the job " + job.Name +
                " (" + job.Entries.Count + " icon(s)). Ctrl+Z doesn't undo writing the job file.");
            jobFolders = null;
        }

        private void SaveJob(string folder)
        {
            string name = IconCapNamePrompt.Ask("Save job", "Job name", "");
            if (name == null)
            {
                RiryLog.Info(RiryLog.IconCap, "Save job cancelled; nothing saved.");
                return;
            }
            IconCapJobFile file = IconCapFiles.ReadJobs(folder);
            if (file.Jobs.Exists(job => string.Equals(job.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                RiryLog.Warn(RiryLog.IconCap, "Job not saved: " + folder + " already has a job named " + name + ".");
                EditorUtility.DisplayDialog("IconCap", "This folder already has a job named " + name + ".", "OK");
                return;
            }
            var saved = new IconCapJob { Name = name, Entries = SavedHere(folder) };
            file.Jobs.Add(saved);
            try { IconCapFiles.WriteJobs(folder, file); }
            catch (Exception error)
            {
                ForgetFiles();
                RiryLog.Exception(RiryLog.IconCap, "Could not save jobs in " + folder, error);
                EditorUtility.DisplayDialog("IconCap", error.Message, "OK");
                return;
            }
            RiryLog.Info(RiryLog.IconCap, "Saved the job " + name + " in " + folder + " (" + saved.Entries.Count +
                " icon(s)). Ctrl+Z doesn't undo writing the job file.");
            jobChoice = file.Jobs.Count - 1;
            Keep();
            ForgetFiles();
            Repaint();
        }

        private void Run(string folder, IconCapJob job)
        {
            // Replaced images move to OLD_<n>, but the new ones take over their GUIDs, so whatever used them shows the new icon.
            List<string> replaced = IconCapFiles.ExistingIcons(folder, job);
            if (replaced.Count > 0 && !EditorUtility.DisplayDialog("IconCap", "Run replaces " + replaced.Count + " existing image(s):\n" +
                    string.Join("\n", replaced.GetRange(0, Math.Min(10, replaced.Count))) +
                    (replaced.Count > 10 ? "\n... and " + (replaced.Count - 10) + " more" : "") +
                    "\n\nThe old images move into a new " + IconCapFiles.OldFolderPrefix + "<n> folder. The new icons keep the old " +
                    "files' GUIDs, so materials and other assets that used those images show the new icons.", "Run", "Cancel"))
            {
                RiryLog.Info(RiryLog.IconCap, "Job " + job.Name + " not run; nothing replaced.");
                return;
            }
            string problems = IconCapFiles.Run(folder, job);
            if (problems.Length > 0)
            {
                RiryLog.Warn(RiryLog.IconCap, "Job " + job.Name + " in " + folder + ": some icons were not remade:\n" + problems);
                EditorUtility.DisplayDialog("IconCap", "Some icons were not remade:\n\n" + problems, "OK");
            }
            ForgetFiles();
            Repaint();
        }

        private void SavePreset()
        {
            string name = IconCapNamePrompt.Ask("Save a preset", "Preset name", presetName);
            if (name == null)
            {
                RiryLog.Info(RiryLog.IconCap, "Save a preset cancelled; nothing saved.");
                return;
            }
            string existing = IconCapFiles.ExistingPreset(name);
            if (existing != null && !EditorUtility.DisplayDialog("IconCap", "The preset " + existing + " already exists" +
                    (existing != name.Trim() ? " (\"" + name + "\" saves to the same file)" : "") + ". Replace it?", "Replace", "Cancel"))
            {
                RiryLog.Info(RiryLog.IconCap, "Not saved: the preset " + existing + " was not replaced.");
                return;
            }
            IconCapFiles.SavePreset(name, IconCapAssets.Copy(settings));
            RiryLog.Info(RiryLog.IconCap, "Saved the preset " + name.Trim() + (existing != null ? ", replacing the old one" : "") +
                ". Ctrl+Z doesn't undo writing the preset file.");
            presetName = name;
            presetNames = null;
            Keep();
            Repaint();
        }

        // A preset's settings; the view stays where it is.
        private void ApplyPreset(IconCapSettings preset)
        {
            if (preset == null || preset.Camera == null)
            {
                RiryLog.Warn(RiryLog.IconCap, "Could not apply preset " + presetName + ". The current settings were kept.");
                presetName = "";
                return;
            }
            Undo.RecordObject(this, SettingsUndo);
            IconCapCamera camera = settings.Camera;
            camera.FovMode = preset.Camera.FovMode;
            camera.Fov = preset.Camera.Fov;
            camera.FarClip = preset.Camera.FarClip;
            camera.Roll = preset.Camera.Roll;
            settings.Size = preset.Size;
            settings.Background = preset.Background ?? new IconCapBackgroundSettings();
            settings.Options = preset.Options ?? new IconCapOptions();
            settings.Effects = preset.Effects ?? new List<IconCapEffect>();
            RiryLog.Info(RiryLog.IconCap, "Applied the preset " + presetName + " (field of view, far clip, roll, size, background, options and effects).");
            GUI.FocusControl(null);
        }

        // ---- Icon Generator -------------------------------------------------------

        private void NewGenerator()
        {
            string path = EditorUtility.SaveFilePanelInProject("New Icon Generator", "Icon Generator", "asset",
                "Outputs are saved beside the Icon Generator.");
            if (string.IsNullOrEmpty(path))
            {
                RiryLog.Info(RiryLog.IconCap, "New Icon Generator cancelled; nothing created.");
                return;
            }
            var created = CreateInstance<IconGenerator>();
            AssetDatabase.CreateAsset(created, path);
            AssetDatabase.SaveAssets();
            RiryLog.Info(RiryLog.IconCap, "Created the Icon Generator " + path + ". Ctrl+Z doesn't undo creating the asset.", created);
            generator = created;
            Keep();
            Repaint();
        }

        private void Regenerate()
        {
            if (generator == null) return;
            string problems = generator.Regenerate();
            if (problems.Length > 0)
            {
                RiryLog.Warn(RiryLog.IconCap, "Icon Generator " + generator.name + ":\n" + problems, generator);
                EditorUtility.DisplayDialog("Icon Generator", problems, "OK");
            }
            else RiryLog.Info(RiryLog.IconCap, "Icon Generator " + generator.name + " remade its outputs.", generator);
        }

        // ---- Restore --------------------------------------------------------------

        /// <summary>Moves the Scene View camera to where the entry was captured from.</summary>
        private static void RestoreCamera(IconCapEntry entry)
        {
            SceneView view = SceneView.lastActiveSceneView;
            if (view == null || entry == null) return;
            IconCapCamera camera = entry.Settings.Camera;
            view.in2DMode = false;
            var lens = view.cameraSettings;
            lens.fieldOfView = camera.SceneFov;
            view.cameraSettings = lens;
            view.orthographic = camera.Orthographic;
            Vector3 forward = camera.Rotation * Vector3.forward;
            if (camera.Orthographic)
            {
                view.LookAtDirect(camera.Position + forward * camera.OrthographicSize, camera.Rotation, camera.OrthographicSize);
            }
            else
            {
                float size = Mathf.Max(0.01f, view.size);
                float distance = size / Mathf.Sin(camera.SceneFov * 0.5f * Mathf.Deg2Rad);
                view.LookAtDirect(camera.Position + forward * distance, camera.Rotation, size);
            }
            view.Repaint();
        }

        /// <summary>Selects the entry's isolated item, or its captured objects.</summary>
        private static void Reselect(IconCapEntry entry)
        {
            if (entry == null) return;
            var selection = new List<UnityEngine.Object>();
            var isolatedItem = SceneObjectId.Find<GameObject>(entry.Objects.Isolated);
            if (isolatedItem != null) selection.Add(isolatedItem);
            else
            {
                foreach (string id in entry.Objects.Renderers)
                {
                    var renderer = SceneObjectId.Find<Renderer>(id);
                    if (renderer != null) selection.Add(renderer.gameObject);
                }
            }
            if (selection.Count > 0) Selection.objects = selection.ToArray();
        }
    }
}

// ============================================================================
// GLOSSARY: IconCap window, state and actions
// IconCapWindow is one partial class: IconCapWindow.cs (state, previews, actions) and IconCapWindow.UI.cs (drawing). The menu entry, Tools > RiryTools > General Tools > PopUp Tools > IconCap, is in Editor/UI/RiryToolsMenuBar.cs; the Main Menu's General Tools > PopUp Tools sub-tab opens it in its own window.
// ============================================================================
//
// IconCapWindow (this part)
//   Open() / OpenPopup() The Tools menu entry (dockable) / the Main Menu's General Tools > PopUp Tools sub-tab (a floating window).
//   SettingsUndo        "IconCap settings": OnGUI compares the settings' JSON before and after each draw (DrawWindow);
//                       a change is put back, recorded and set again, so Ctrl+Z undoes Size, a loaded preset, the
//                       effect stack, camera, background and options. Capture only selected, the object slots and
//                       Isolated item record the same way (RiryToolGUI.Set). Repaints on Undo/Redo.
//   Kept / Keep() / OnUndoRedo()  Everything else (session, latest, last capture and save, export folder, generators,
//                       job, preset name, folds, scroll), kept after each draw and action and put back after any
//                       Undo/Redo, so Ctrl+Z of a setting never reverts captures or exports.
//   Logging             Run and Regenerate problems go to the Console as well as the dialog; a preview error is logged
//                       once per message (loggedPreviewProblems), with its stack.
//   [SerializeField]    settings, onlySelected, slots, isolated, exportFolder, session, latest, lastSavedPath,
//                       lastCapture, lastSave, throughGenerator, generator, largePreviews, jobChoice, presetName,
//                       the fold states, scroll.
//   IsolatedDeleted     The isolated item was set and is gone (blocks Capture until cleared); false for an empty field.
//   Watch() / RenderPreview(side) / ReleasePreviews()  The live preview.
//   Capture / SaveAsPng / SaveAgain / Export / RemoveAt  Captures and saves (IconCapRenderer, IconCapFiles).
//   Jobs / SavedHere / AddToJob / SaveJob / Run          Jobs in a folder's .iconcap.json (IconCapFiles).
//   SavePreset / ApplyPreset / NewGenerator / Regenerate / RestoreCamera / Reselect  The remaining buttons.
