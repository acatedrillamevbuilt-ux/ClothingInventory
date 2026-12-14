using Microsoft.Data.SqlClient;
using ClothingInventory.Data;
using ClothingInventory.Models;
using ClothingInventory.Services;

namespace ClothingInventory.Forms
{
    public static class ShiftActions
    {
        public static bool ClockIn(Form owner, StaffMember me)
        {
            var shifts = new ShiftService();

            ClockInResult result;
            try
            {
                result = shifts.ClockIn(me);

                if (result.Outcome == ClockInOutcome.OtherOnShift)
                {
                    bool yes = Theme.Confirm(owner, "Take over the till?",
                        $"{result.OtherName} is still clocked in. Taking over ends their shift now and starts yours.",
                        "Take over", "Cancel");
                    if (!yes) return false;

                    result = shifts.ClockIn(me, true);
                }
            }
            catch (SqlException)
            {
                Theme.Snack(owner, "Can't reach the database. Please try again.", true);
                return false;
            }

            switch (result.Outcome)
            {
                case ClockInOutcome.Started:
                    Theme.Snack(owner, "You're on shift. Sales are now credited to you.");
                    return true;
                case ClockInOutcome.AlreadyOnShift:
                    Theme.Snack(owner, "You're already on shift.");
                    return true;
                default:
                    Theme.Snack(owner, "Someone else clocked in just now. Please try again.", true);
                    return false;
            }
        }

        // Ends your own shift and shows the summary
        public static void ClockOut(Form owner, StaffMember me, bool confirm = true)
        {
            var shifts = new ShiftService();

            try
            {
                var current = shifts.Current();
                if (current == null || current.StaffId != me.Id)
                {
                    Theme.Snack(owner, "You're not on shift.");
                    return;
                }

                if (confirm)
                {
                    bool yes = Theme.Confirm(owner, "End your shift?",
                        "You'll be clocked out. Sales after this aren't credited to anyone until the next person clocks in.",
                        "Clock out", "Stay on shift");
                    if (!yes) return;
                }

                var summary = shifts.ClockOut(current, me.Name);
                if (summary != null)
                    using (var dialog = new ShiftSummaryDialog(summary))
                        dialog.ShowDialog(owner);
            }
            catch (SqlException)
            {
                Theme.Snack(owner, "Can't reach the database. Please try again.", true);
            }
        }

        // A manager ends somebody else's shift (for example, they forgot to clock out)
        public static void EndShift(Form owner, StaffMember manager, ShiftInfo shift)
        {
            bool yes = Theme.Confirm(owner, $"End {shift.StaffName}'s shift?",
                $"{shift.StaffName} has been clocked in since {shift.StartedAt:HH:mm}. This ends their shift now.",
                "End shift", "Cancel");
            if (!yes) return;

            try
            {
                var summary = new ShiftService().ClockOut(shift, manager.Name);
                if (summary != null)
                    using (var dialog = new ShiftSummaryDialog(summary))
                        dialog.ShowDialog(owner);
            }
            catch (SqlException)
            {
                Theme.Snack(owner, "Can't reach the database. Please try again.", true);
            }
        }
    }

    // Shown when a shift ends: who, when, and what was sold
    public class ShiftSummaryDialog : Form
    {
        public ShiftSummaryDialog(ShiftSummary s)
        {
            Text = "Shift summary";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(460, 320);

            var title = new Label { Text = "Shift ended", Font = Theme.TitleLarge, AutoSize = false };
            var who = new Label { Text = s.StaffName, Font = Theme.TitleMedium, AutoSize = false };
            var times = new Label
            {
                Text = $"{s.StartedAt:ddd d MMM, HH:mm} to {s.EndedAt:HH:mm}   \u00B7   {ShiftFormat.Length(s.Length)}",
                Font = Theme.BodyLarge,
                AutoSize = false
            };
            var revenue = new Label
            {
                Text = s.Revenue.ToString("C2"),
                Font = new Font("Segoe UI Semibold", 22F),
                AutoSize = false
            };
            var counts = new Label
            {
                Text = $"{s.Orders:N0} order(s)   \u00B7   {s.Items:N0} item(s) sold",
                Font = Theme.BodyLarge,
                AutoSize = false
            };
            var note = new Label
            {
                Text = s.AutoClosed ? "This shift was closed automatically because nobody clocked out." : "",
                Font = Theme.BodyMedium,
                AutoSize = false
            };
            var done = new Button { Name = "btnDone", Text = "Done", DialogResult = DialogResult.OK };

            Controls.AddRange(new Control[] { title, who, times, revenue, counts, note, done });
            Theme.Apply(this, Theme.SurfaceContainerHigh);

            title.SetBounds(24, 24, 412, 32);
            who.SetBounds(24, 70, 412, 28);
            times.ForeColor = Theme.OnSurfaceVariant;
            times.SetBounds(24, 102, 412, 26);
            revenue.SetBounds(24, 148, 412, 40);
            counts.ForeColor = Theme.OnSurfaceVariant;
            counts.SetBounds(24, 192, 412, 26);
            note.ForeColor = Theme.Warning;
            note.SetBounds(24, 226, 412, 24);

            done.SetBounds(460 - 24 - 120, 320 - 24 - 40, 120, 40);
            Theme.StyleButton(done, M3Button.Filled, "\uE73E");
            AcceptButton = done;
            CancelButton = done;
        }
    }
}