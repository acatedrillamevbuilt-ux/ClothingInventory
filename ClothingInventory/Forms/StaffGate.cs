using ClothingInventory.Services;

namespace ClothingInventory.Forms
{
    // Signs a staff member in. On success, StaffSession.Current says who it is.
    public static class StaffGate
    {
        public static bool SignIn(Form owner)
        {
            var staff = new StaffService();

            // Very first use: create the manager account
            if (staff.NeedsSetup())
            {
                using var setup = new StaffEditDialog(StaffEditMode.FirstManager, staff);
                if (setup.ShowDialog(owner) != DialogResult.OK || setup.Saved == null) return false;

                StaffSession.Current = setup.Saved;
                return true;
            }

            using var dialog = new StaffSignInDialog(staff);
            if (dialog.ShowDialog(owner) != DialogResult.OK || dialog.Member == null) return false;

            StaffSession.Current = dialog.Member;
            return true;
        }
    }
}