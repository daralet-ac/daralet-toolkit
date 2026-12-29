using System;
using DaraletPlayer.Feed;
using Decal.Adapter;
using ImGuiNET;

namespace DaraletPlayer.Ui {
    /// <summary>
    /// The question Train asks first, since a click there spends skill credits: a small popup at the button, as the Options
    /// window's exits have, not a modal, which greys out the whole screen.
    /// </summary>
    internal sealed partial class AttributesPanel {
        private const string TrainPopup = "attributes-train";

        /// <summary>The skill being asked about, as its row was when Train was pressed.</summary>
        private StatRow training;

        /// <summary>The popup's to be opened, at the window's own ID scope, where it's drawn.</summary>
        private bool openTrain;

        private void AskTrain(StatRow row) {
            training = row;
            openTrain = true;
        }

        private void RenderTrainPopup() {
            if (openTrain) {
                openTrain = false;
                ImGui.OpenPopup(TrainPopup);
            }

            if (!ImGui.BeginPopup(TrainPopup)) {
                return;
            }

            var row = training;

            if (row == null) {
                ImGui.CloseCurrentPopup();
                ImGui.EndPopup();
                return;
            }

            // looked at again each frame, in case they've been spent since it was asked
            var credits = CoreManager.Current.CharacterFilter.SkillPoints;
            var enough = credits >= row.TrainCost;

            Widgets.PopupText($"Train {row.Name} for {Words.Count(row.TrainCost, "skill credit")}? "
                + (enough ? $"You have {credits}, and would have {credits - row.TrainCost} left."
                    : $"You only have {credits}."));

            if (Widgets.Button("Train##attributes-train", enough && !ClientTraining.Broken, "Spends the credits.")) {
                if (ClientTraining.TrainSkill((uint)row.Skill, row.TrainCost)) {
                    raising[row.Key] = (DateTime.UtcNow, credits);
                }

                training = null;
                ImGui.CloseCurrentPopup();
            }

            ImGui.SameLine();

            if (ImGui.Button("Cancel##attributes-train")) {
                training = null;
                ImGui.CloseCurrentPopup();
            }

            ImGui.EndPopup();
        }
    }
}
