using ClothingInventory.Data;
using ClothingInventory.Models;

namespace ClothingInventory.Services
{
    public class ShiftService
    {
        // Raised inside this app whenever someone clocks in or out, so screens can refresh themselves
        public static event EventHandler? Changed;
        public static void RaiseChanged() => Changed?.Invoke(null, EventArgs.Empty);

        private readonly ShiftRepository _repo = new ShiftRepository();

        public ShiftInfo? Current() => _repo.Current();

        public ClockInResult ClockIn(StaffMember who, bool handover = false)
        {
            var result = _repo.ClockIn(who.Id, handover, who.Name);
            if (result.Outcome == ClockInOutcome.Started) RaiseChanged();
            return result;
        }

        public ShiftSummary? ClockOut(ShiftInfo shift, string endedBy)
        {
            string reason = endedBy == shift.StaffName ? "Clocked out" : $"Ended by {endedBy}";

            var summary = _repo.ClockOut(shift.Id, reason);
            if (summary != null) RaiseChanged();
            return summary;
        }

        // Managers see everyone's shifts; staff see their own
        public List<ShiftRow> Recent(StaffMember viewer, int count = 20) =>
            _repo.Recent(viewer.IsManager ? null : viewer.Id, count);
    }
}