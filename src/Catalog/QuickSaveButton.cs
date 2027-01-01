// Better Build - fan-made mod for The Sims 3 by Jojobou.
// Not affiliated with or endorsed by Electronic Arts or Maxis.
// The Sims is a trademark of Electronic Arts Inc.

using System;
using System.Reflection;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterBuildByJojobou
{
    /*
     * Better Build - Quick Save
     *
     * UI architecture:
     * - Room Normal       : 0x0BC50020
     * - Function Normal   : 0x0BC50020
     * - Collection Normal : 0x0BC50020
     * - Room Extended     : 0x00000207
     * - Function Extended : 0x00000207
     *
     * Save flow:
     * 1) Click the floppy button.
     * 2) Ask EA's OptionsModel whether saving is available.
     * 3) Call EA's native OptionsModel.SaveGame() where the player is: Buy and
     *    Build (or Edit Town's lot) stay open.
     *
     * No custom save-file writing.
     * No bypass of EA save restrictions.
     * No continuous polling.
     */
    public static class QuickSaveButton
    {
        private const uint RoomWindowID = 0x00002000U;
        private const uint FunctionWindowID = 0x00002001U;
        private const uint CollectionWindowID = 0x00000410U;

        private const uint NormalSaveButtonID = 0x0bc50020U;
        private const uint ExpandedSaveButtonID = 0x00000207U;

        private static readonly BindingFlags InstanceFlags =
            BindingFlags.Instance |
            BindingFlags.NonPublic |
            BindingFlags.Public;

        private static BuyController mController;

        private static WindowBase mRoomWindow;
        private static WindowBase mFunctionWindow;
        private static WindowBase mCollectionWindow;

        private static ExpandableCatalogGrid mRoomGrid;
        private static ExpandableCatalogGrid mFunctionGrid;
        private static ExpandableCatalogGrid mCollectionGrid;

        private static Button mRoomNormalButton;
        private static Button mFunctionNormalButton;
        private static Button mCollectionNormalButton;
        private static Button mRoomExpandedButton;
        private static Button mFunctionExpandedButton;

        private static bool sSaveSequenceRunning;

        private static string Localize(string key)
        {
            return Localization.LocalizeString(
                "Jojobou/BetterBuild/QuickSaveButton:" + key,
                new object[0]
            );
        }

        public static void Attach(BuyController controller)
        {
            if (controller == null)
            {
                return;
            }

            if (!object.ReferenceEquals(
                    mController,
                    controller))
            {
                DetachUI();

                mController = controller;

                mController.Detach -=
                    OnControllerDetach;

                mController.Detach +=
                    OnControllerDetach;
            }

            RefreshControllerBindings();
            RefreshUIBindings();
            UpdateNormalControlsVisibility();
            SyncButtons();
        }

        private static void RefreshControllerBindings()
        {
            if (mController == null)
            {
                return;
            }

            mRoomWindow =
                mController.GetChildByID(
                    RoomWindowID,
                    true
                );

            mFunctionWindow =
                mController.GetChildByID(
                    FunctionWindowID,
                    true
                );

            mCollectionWindow =
                mController.GetChildByID(
                    CollectionWindowID,
                    true
                );

            FieldInfo roomGridField =
                BetterBuildReflection.BuyField("mGridSortByRoom");

            ExpandableCatalogGrid roomGrid =
                roomGridField != null
                    ? roomGridField.GetValue(mController)
                        as ExpandableCatalogGrid
                    : null;

            if (!object.ReferenceEquals(
                    mRoomGrid,
                    roomGrid))
            {
                if (mRoomGrid != null)
                {
                    mRoomGrid.ExpandChanged -=
                        OnRoomExpandChanged;
                }

                mRoomGrid = roomGrid;
            }

            if (mRoomGrid != null)
            {
                mRoomGrid.ExpandChanged -=
                    OnRoomExpandChanged;

                mRoomGrid.ExpandChanged +=
                    OnRoomExpandChanged;
            }

            FieldInfo functionGridField =
                BetterBuildReflection.BuyField("mGridSortByFunction");

            ExpandableCatalogGrid functionGrid =
                functionGridField != null
                    ? functionGridField.GetValue(mController)
                        as ExpandableCatalogGrid
                    : null;

            if (!object.ReferenceEquals(
                    mFunctionGrid,
                    functionGrid))
            {
                if (mFunctionGrid != null)
                {
                    mFunctionGrid.ExpandChanged -=
                        OnFunctionExpandChanged;
                }

                mFunctionGrid = functionGrid;
            }

            if (mFunctionGrid != null)
            {
                mFunctionGrid.ExpandChanged -=
                    OnFunctionExpandChanged;

                mFunctionGrid.ExpandChanged +=
                    OnFunctionExpandChanged;
            }

            FieldInfo collectionGridField =
                BetterBuildReflection.BuyField("mGridCollection");

            ExpandableCatalogGrid collectionGrid =
                collectionGridField != null
                    ? collectionGridField.GetValue(mController)
                        as ExpandableCatalogGrid
                    : null;

            if (!object.ReferenceEquals(
                    mCollectionGrid,
                    collectionGrid))
            {
                if (mCollectionGrid != null)
                {
                    mCollectionGrid.ExpandChanged -=
                        OnCollectionExpandChanged;
                }

                mCollectionGrid = collectionGrid;
            }

            if (mCollectionGrid != null)
            {
                mCollectionGrid.ExpandChanged -=
                    OnCollectionExpandChanged;

                mCollectionGrid.ExpandChanged +=
                    OnCollectionExpandChanged;
            }
        }

        private static void RefreshUIBindings()
        {
            Button roomNormal = null;
            Button functionNormal = null;
            Button collectionNormal = null;
            Button roomExpanded = null;
            Button functionExpanded = null;

            if (mRoomWindow != null)
            {
                roomNormal =
                    mRoomWindow.GetChildByID(
                        NormalSaveButtonID,
                        true
                    ) as Button;
            }

            if (mFunctionWindow != null)
            {
                functionNormal =
                    mFunctionWindow.GetChildByID(
                        NormalSaveButtonID,
                        true
                    ) as Button;
            }

            if (mCollectionWindow != null)
            {
                collectionNormal =
                    mCollectionWindow.GetChildByID(
                        NormalSaveButtonID,
                        true
                    ) as Button;
            }

            if (mRoomGrid != null)
            {
                roomExpanded =
                    mRoomGrid.GetChildByID(
                        ExpandedSaveButtonID,
                        true
                    ) as Button;
            }

            if (mFunctionGrid != null)
            {
                functionExpanded =
                    mFunctionGrid.GetChildByID(
                        ExpandedSaveButtonID,
                        true
                    ) as Button;
            }

            RebindButton(
                ref mRoomNormalButton,
                roomNormal
            );

            RebindButton(
                ref mFunctionNormalButton,
                functionNormal
            );

            RebindButton(
                ref mCollectionNormalButton,
                collectionNormal
            );

            RebindButton(
                ref mRoomExpandedButton,
                roomExpanded
            );

            RebindButton(
                ref mFunctionExpandedButton,
                functionExpanded
            );
        }

        private static void RebindButton(
            ref Button current,
            Button next)
        {
            if (object.ReferenceEquals(
                current,
                next))
            {
                return;
            }

            if (current != null)
            {
                current.Click -=
                    OnSaveButtonClick;
            }

            current = next;

            if (current != null)
            {
                current.TooltipText =
                    Localize("Tooltip");

                current.Click -=
                    OnSaveButtonClick;

                current.Click +=
                    OnSaveButtonClick;
            }
        }

        private static void SyncButtons()
        {
            SyncButton(mRoomNormalButton);
            SyncButton(mFunctionNormalButton);
            SyncButton(mCollectionNormalButton);
            SyncButton(mRoomExpandedButton);
            SyncButton(mFunctionExpandedButton);
        }

        private static void SyncButton(
            Button button)
        {
            if (button == null)
            {
                return;
            }

            // Prevent a second click while Buy -> Live -> Save is running.
            button.Enabled =
                !sSaveSequenceRunning;
        }

        private static void OnSaveButtonClick(
            WindowBase sender,
            UIButtonClickEventArgs eventArgs)
        {
            if (sSaveSequenceRunning)
            {
                return;
            }

            // A save is already running (EA's save can be slow in Edit Town).
            if (IsNativeSaveInProgress())
            {
                return;
            }

            // Save, or Save as: the button's menu. (Not shown: saved at once, as before.)
            if (SaveMenu.Toggle(sender, new Sims3.Gameplay.Function(SaveFromBuy), new Sims3.Gameplay.Function(SaveAsFromBuy)))
            {
                return;
            }

            SaveFromBuy();
        }

        private static void SaveFromBuy()
        {
            StartBuySave();
        }

        private static void SaveAsFromBuy()
        {
            StartSaveAs(mController);
        }

        private static void StartBuySave()
        {
            if (sSaveSequenceRunning || IsNativeSaveInProgress())
            {
                return;
            }

            sSaveSequenceRunning = true;

            SyncButtons();

            Audio.StartSound(
                "ui_primary_button"
            );

            /*
             * Clean up any active UI drag before saving.
             */
            UIManager.CancelAnyDragDropNow();

            /*
             * Stay in Buy/Build (or Edit Town lot) and let EA's own SaveGame()
             * run from where the player is. The mode is not changed, so the
             * player is not sent back to Live mode or to the map view.
             */
            StartNativeSave();
            ScheduleHandToolRestore(mController, 1000f);
        }

        /*
         * Used by the Build mode catalog: save in place, stay in Build.
         */
        /*
         * EA's SaveGameSynchronous calls UserToolUtils.OnClose(), which closes
         * the active user tool (the hand tool). Saving from the menu works
         * because leaving the menu re-selects it; saving in place does not.
         *
         * Once the save is finished we call the SAME controller method the H
         * key / the hand button runs:
         *   Buy   : BuyController.OnHandTool(sender, UIButtonClickEventArgs)
         *   Build : BuildController.OnHandClick(sender, UIButtonClickEventArgs)
         */
        private static int sRestoreChecks;

        private static object sToolController;

        private static void ScheduleHandToolRestore(
            object controller,
            float delayMilliseconds)
        {
            sToolController = controller;

            try
            {
                Simulator.AddObject(
                    new Sims3.Gameplay.OneShotFunctionTask(
                        new Sims3.Gameplay.Function(RestoreHandToolWhenSaved),
                        StopWatch.TickStyles.Milliseconds,
                        delayMilliseconds
                    )
                );
            }
            catch (System.Exception bbLogged)
            {
                BetterBuildLog.Quiet("QuickSaveButton.ScheduleHandToolRestore", bbLogged);
            }
        }

        private static void RestoreHandToolWhenSaved()
        {
            // Wait until EA's save has really finished. The tool is never given back while
            // a save runs: past a long wait it is left as the save put it.
            if (IsNativeSaveInProgress())
            {
                if (sRestoreChecks < 600)
                {
                    sRestoreChecks++;
                    ScheduleHandToolRestore(sToolController, 500f);
                    return;
                }

                sRestoreChecks = 0;
                sToolController = null;
                return;
            }

            sRestoreChecks = 0;

            object controller = sToolController;
            sToolController = null;

            if (controller == null)
            {
                return;
            }

            // Only in the mode the save was started from, still open. The player may have
            // left Buy or Build mode meanwhile: the hand tool given back in Live mode would
            // take the scene's clicks and keys away from the game (the speed keys with
            // them), and the game would look frozen.
            if (!ModeStillOpen(controller))
            {
                return;
            }

            try
            {
                string methodName =
                    controller is BuyController
                        ? "OnHandTool"
                        : "OnHandClick";

                MethodInfo handMethod =
                    controller.GetType().GetMethod(
                        methodName,
                        InstanceFlags,
                        null,
                        new Type[]
                        {
                            typeof(WindowBase),
                            typeof(UIButtonClickEventArgs)
                        },
                        null
                    );

                if (handMethod == null)
                {
                    return;
                }

                handMethod.Invoke(
                    controller,
                    new object[]
                    {
                        null,
                        new UIButtonClickEventArgs()
                    }
                );

            }
            catch (System.Exception bbLogged)
            {
                BetterBuildLog.Quiet("QuickSaveButton.RestoreHandToolWhenSaved", bbLogged);

            }
        }

        // Whether the Buy or Build screen a save was started from is still the one open.
        private static bool ModeStillOpen(object controller)
        {
            try
            {
                WindowBase screen = controller as WindowBase;

                return screen != null
                    && !screen.Disposed
                    && screen.Visible
                    && Sims3.Gameplay.Core.LotManager.sIsBuildBuyModeOn
                    && UIManager.GetModalWindow() == null;
            }
            catch (System.Exception exception)
            {
                BetterBuildLog.Quiet("QuickSaveButton.ModeStillOpen", exception);
                return false;
            }
        }

        private static BuildController sBuildController;

        // Build mode's save button: the same menu.
        public static void SaveInPlace(BuildController controller, WindowBase button)
        {
            if (IsNativeSaveInProgress())
            {
                return;
            }

            sBuildController = controller;

            if (SaveMenu.Toggle(button, new Sims3.Gameplay.Function(SaveFromBuild), new Sims3.Gameplay.Function(SaveAsFromBuild)))
            {
                return;
            }

            SaveFromBuild();
        }

        private static void SaveFromBuild()
        {
            SaveInPlace(sBuildController);
        }

        private static void SaveAsFromBuild()
        {
            StartSaveAs(sBuildController);
        }

        private static void SaveInPlace(BuildController controller)
        {
            if (controller == null || IsNativeSaveInProgress())
            {
                return;
            }

            Audio.StartSound(
                "ui_primary_button"
            );

            UIManager.CancelAnyDragDropNow();


            StartNativeSave();
            ScheduleHandToolRestore(controller, 1000f);
        }

        private static void StartNativeSave()
        {
            /*
             * Do not pre-empt EA's own save restrictions.
             *
             * OptionsModel.SaveGame() is asynchronous: EA schedules its own
             * SaveGameTask, which performs the normal IsSaveDisabled/modal/
             * screen-grab/etc. checks and displays EA's native messages.
             */
            object optionsModel =
                Responder.Instance != null
                    ? (object)Responder.Instance.OptionsModel
                    : null;

            if (optionsModel == null)
            {
                FinishSaveSequence();

                ShowSystemNotification(
                    Localize("SaveSystemNotFound")
                );

                return;
            }

            try
            {
                MethodInfo saveMethod =
                    optionsModel.GetType().GetMethod(
                        "SaveGame",
                        InstanceFlags,
                        null,
                        Type.EmptyTypes,
                        null
                    );

                if (saveMethod == null)
                {
                    FinishSaveSequence();

                    ShowSystemNotification(
                        Localize("SaveCommandNotFound")
                    );

                    return;
                }

                saveMethod.Invoke(
                    optionsModel,
                    null
                );

                FinishSaveSequence();
            }
            catch (System.Exception bbLogged)
            {
                BetterBuildLog.Quiet("QuickSaveButton.StartNativeSave", bbLogged);

                FinishSaveSequence();

                ShowSystemNotification(
                    Localize("SaveStartFailed")
                );
            }
        }

        /*
         * Save as: a new save under another name, the save in use left as it is.
         *
         * It runs in its own simulator task, as the game's own "Save as" entry (PuckCommon)
         * and NRaas Saver do: the game's dialogs wait inside a task. The steps are the
         * game's own (OptionsModel.SaveGameSynchronous with forceSaveAs), done here one by
         * one so that each can be checked and none fails in silence (the game's one-shot
         * task swallows every exception, and a name dialog that cannot open answers with an
         * empty name, which the game takes as "do not save"):
         * 1) the game's name dialog, with the current name in it;
         * 2) a name already used by another save: the game's own question, then that save
         *    is removed (as the game does); the name of the save in use: a plain save;
         * 3) the name is given to the game, which saves under it (forceUseSaveName, what the
         *    game's autosave does), and is taken back if the game did not save.
         * If the name dialog cannot be opened, the save is made under the current name with
         * the next free number, and a message says which.
         */
        private static object sSaveAsController;
        private const int SaveNameLength = 23;      // the game's limit (StringInputDialog, SaveGameName)

        private static void StartSaveAs(object controller)
        {
            if (controller == null || sSaveSequenceRunning || IsNativeSaveInProgress())
            {
                return;
            }

            sSaveSequenceRunning = true;
            sSaveAsController = controller;
            SyncButtons();
            Audio.StartSound("ui_primary_button");
            UIManager.CancelAnyDragDropNow();

            try
            {
                Simulator.AddObject(
                    new Sims3.Gameplay.OneShotFunctionTask(
                        new Sims3.Gameplay.Function(SaveAsTask)));
            }
            catch (System.Exception exception)
            {
                BetterBuildLog.Error("QuickSaveButton.StartSaveAs", exception);
                FinishSaveSequence();
                ShowSystemNotification(Localize("SaveStartFailed"));
            }
        }

        private static void SaveAsTask()
        {
            IOptionsModel model = null;
            string before = null;
            bool named = false;

            try
            {
                model = Responder.Instance.OptionsModel;
                before = model.SaveName;

                // A game never saved has no name yet: the plain save asks for one.
                if (string.IsNullOrEmpty(before))
                {
                    model.SaveGame(true);
                    return;
                }

                string current = WithoutExtension(before);
                string name = AskSaveName(current);

                if (name == null)
                {
                    return;                         // cancelled
                }

                name = WithoutExtension(name.Trim());

                if (name.Length == 0)
                {
                    // The name dialog could not be opened: the next free numbered name.
                    name = NumberedName(current);
                    ShowSystemNotification(Localize("SaveAsAuto") + " " + name);
                }
                else if (string.Equals(name, current, System.StringComparison.OrdinalIgnoreCase))
                {
                    model.SaveGame(true);           // the same name: a plain save
                    return;
                }
                else if (SaveExists(name))
                {
                    string question = Localization.LocalizeString("Ui/Caption/Options:SaveConfirm", new object[0]);

                    if (!AcceptCancelDialog.Show(question, true))
                    {
                        return;
                    }

                    GameUtils.DeleteSaveFile(name);
                }

                model.SaveName = name + ".sims3";
                named = true;

                if (model.SaveGame(true, true))
                {
                    named = false;                  // saved: the new name is the game's now
                }
            }
            catch (System.Exception exception)
            {
                BetterBuildLog.Error("QuickSaveButton.SaveAsTask", exception);
                ShowSystemNotification(
                    Localize("SaveStartFailed") + " (" + exception.GetType().Name + ": " + exception.Message + ")");
            }
            finally
            {
                // Not saved: the save in use keeps its name.
                if (named && model != null)
                {
                    try
                    {
                        model.SaveName = before;
                    }
                    catch (System.Exception exception)
                    {
                        BetterBuildLog.Quiet("QuickSaveButton.SaveAsTask (name)", exception);
                    }
                }

                object controller = sSaveAsController;
                sSaveAsController = null;
                FinishSaveSequence();

                // The game's save closes the tools: the hand tool is given back.
                if (controller != null)
                {
                    ScheduleHandToolRestore(controller, 500f);
                }
            }
        }

        // The game's name dialog, as its own save as shows it. Null: cancelled. Empty: the
        // dialog could not be opened (it answers at once with nothing).
        private static string AskSaveName(string current)
        {
            string title = Localization.LocalizeString("Ui/Caption/GameEntry/MainMenu:NewTownTitle", new object[0]);
            string prompt = Localization.LocalizeString("Ui/Caption/GameEntry/MainMenu:NewTownPrompt", new object[0]);
            string name = ShowNameDialog(title, prompt, current);

            if (name != null && name.Length == 0)
            {
                // Better Build keeps a copy of that dialog loaded for its text field's picture:
                // it is let go (it comes back when next needed) and the dialog is asked again.
                BetterBuildPictures.ReleaseFieldDialog();
                name = ShowNameDialog(title, prompt, current);
            }

            return name;
        }

        private static string ShowNameDialog(string title, string prompt, string current)
        {
            return StringInputDialog.Show(
                title,
                prompt,
                current,
                -1,
                ThumbnailKey.kInvalidThumbnailKey,
                new Vector2(-1f, -1f),
                StringInputDialog.Validation.SaveGameName,
                false,
                ModalDialog.PauseMode.PauseSimulator,
                true,
                true);
        }

        private static string WithoutExtension(string name)
        {
            if (name != null && name.ToLower().EndsWith(".sims3"))
            {
                return name.Substring(0, name.Length - 6);
            }

            return name ?? string.Empty;
        }

        // Whether a save has that name (the game's own test, OptionsModel.SaveFileNameExists).
        private static bool SaveExists(string name)
        {
            foreach (string file in new WorldFileSearch(1U))
            {
                if (string.Equals(WithoutExtension(file), name, System.StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        // The name with the next free number: "Town" gives "Town 2", "Town 2" gives "Town 3".
        private static string NumberedName(string name)
        {
            string stem = name.TrimEnd(' ', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9');

            if (stem.Length == 0)
            {
                stem = name;
            }

            for (int number = 2; number < 1000; number++)
            {
                string suffix = " " + number.ToString();
                string candidate = stem.Length + suffix.Length > SaveNameLength
                    ? stem.Substring(0, SaveNameLength - suffix.Length).TrimEnd(' ') + suffix
                    : stem + suffix;

                if (!SaveExists(candidate))
                {
                    return candidate;
                }
            }

            return stem;
        }

        private static void FinishSaveSequence()
        {
            sSaveSequenceRunning = false;

            // If Buy UI still exists for any reason, re-enable its buttons.
            SyncButtons();
        }

        private static void ShowSystemNotification(
            string text)
        {
            StyledNotification.Show(
                new StyledNotification.Format(
                    text,
                    StyledNotification.NotificationStyle.kSystemMessage
                )
            );
        }

        private static void OnRoomExpandChanged()
        {
            RefreshControllerBindings();
            RefreshUIBindings();
            UpdateNormalControlsVisibility();
            SyncButtons();
        }

        private static void OnFunctionExpandChanged()
        {
            RefreshControllerBindings();
            RefreshUIBindings();
            UpdateNormalControlsVisibility();
            SyncButtons();
        }

        private static void OnCollectionExpandChanged()
        {
            RefreshControllerBindings();
            RefreshUIBindings();
            UpdateNormalControlsVisibility();
            SyncButtons();
        }

        private static void UpdateNormalControlsVisibility()
        {
            if (mRoomGrid != null &&
                mRoomNormalButton != null)
            {
                mRoomNormalButton.Visible =
                    !mRoomGrid.Expanded;
            }

            if (mFunctionGrid != null &&
                mFunctionNormalButton != null)
            {
                mFunctionNormalButton.Visible =
                    !mFunctionGrid.Expanded;
            }

            if (mCollectionGrid != null &&
                mCollectionNormalButton != null)
            {
                mCollectionNormalButton.Visible =
                    !mCollectionGrid.Expanded;
            }
        }

        private static void OnControllerDetach(
            WindowBase sender,
            UIEventArgs eventArgs)
        {
            DetachUI();
        }

        private static bool IsNativeSaveInProgress()
        {
            try
            {
                object optionsModel =
                    Responder.Instance != null
                        ? (object)Responder.Instance.OptionsModel
                        : null;

                if (optionsModel == null)
                {
                    return false;
                }

                PropertyInfo property =
                    optionsModel.GetType().GetProperty(
                        "SaveGameInProgress",
                        BindingFlags.Instance |
                        BindingFlags.Public |
                        BindingFlags.NonPublic
                    );

                if (property == null)
                {
                    return false;
                }

                return (bool)property.GetValue(optionsModel, null);
            }
            catch (System.Exception bbLogged)
            {
                BetterBuildLog.Quiet("QuickSaveButton.IsNativeSaveInProgress", bbLogged);

                return false;
            }
        }

        private static void DetachUI()
        {
            UnbindButton(
                ref mRoomNormalButton
            );

            UnbindButton(
                ref mFunctionNormalButton
            );

            UnbindButton(
                ref mCollectionNormalButton
            );

            UnbindButton(
                ref mRoomExpandedButton
            );

            UnbindButton(
                ref mFunctionExpandedButton
            );

            if (mRoomGrid != null)
            {
                mRoomGrid.ExpandChanged -=
                    OnRoomExpandChanged;
            }

            if (mFunctionGrid != null)
            {
                mFunctionGrid.ExpandChanged -=
                    OnFunctionExpandChanged;
            }

            if (mCollectionGrid != null)
            {
                mCollectionGrid.ExpandChanged -=
                    OnCollectionExpandChanged;
            }

            if (mController != null)
            {
                mController.Detach -=
                    OnControllerDetach;
            }

            mRoomWindow = null;
            mFunctionWindow = null;
            mCollectionWindow = null;

            mRoomGrid = null;
            mFunctionGrid = null;
            mCollectionGrid = null;

            mController = null;
        }

        private static void UnbindButton(
            ref Button button)
        {
            if (button != null)
            {
                button.Click -=
                    OnSaveButtonClick;
            }

            button = null;
        }
    }
}