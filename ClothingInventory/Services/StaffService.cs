using Microsoft.Data.SqlClient;
using ClothingInventory.Data;
using ClothingInventory.Models;

namespace ClothingInventory.Services
{
    // Who is signed in to the Staff window right now (null when nobody is)
    public static class StaffSession
    {
        public static StaffMember? Current { get; set; }
    }

    public record StaffResult(bool Success, string Message, string Field = "");
    public record SignInResult(PinResult Result, StaffMember? Member, int AttemptsLeft, TimeSpan LockFor);

    public class StaffService
    {
        private const int AttemptsPerRound = 5;
        private readonly StaffRepository _repo = new StaffRepository();

        public StaffService()
        {
            StaffRepository.EnsureSchema();
            MigrateOldPin();
        }

        // The single PIN from the earlier version becomes the first manager account
        private void MigrateOldPin()
        {
            if (_repo.Count() > 0) return;

            string? old = SettingsStore.Get("StaffPinHash");
            if (string.IsNullOrEmpty(old)) return;

            try
            {
                _repo.Add("Manager", "Manager", old);
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                // Another PC created it first
            }
        }

        public bool NeedsSetup() => _repo.Count() == 0;
        public List<StaffMember> ActiveStaff() => _repo.GetAll(true);
        public List<StaffMember> AllStaff() => _repo.GetAll(false);

        public List<TeamRow> TeamRows()
        {
            var current = new ShiftRepository().Current();

            return _repo.GetAll(false).Select(s => new TeamRow
            {
                StaffId = s.Id,
                Name = s.Name,
                Role = s.Role,
                Status = s.IsActive ? "Active" : "Inactive",
                Shift = current != null && current.StaffId == s.Id ? $"On shift since {current.StartedAt:HH:mm}" : ""
            }).ToList();
        }

        private static string? CheckName(string name)
        {
            if (name.Length < 2) return "Enter at least 2 characters";
            if (name.Length > 40) return "40 characters at most";
            return null;
        }

        private static bool IsRole(string role) => role == "Manager" || role == "Staff";

        // ---------- Creating and changing accounts ----------
        public StaffResult CreateFirstManager(string name, string pin)
        {
            name = name.Trim();

            string? problem = CheckName(name);
            if (problem != null) return new(false, problem, "name");

            problem = PinService.CheckRules(pin);
            if (problem != null) return new(false, problem, "pin");

            if (_repo.Count() > 0) return new(false, "A manager account already exists.");

            try
            {
                _repo.Add(name, "Manager", PinHasher.Hash(pin));
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return new(false, "That name is already taken", "name");
            }

            return new(true, "Manager account created.");
        }

        public StaffResult AddStaff(string name, string role, string pin)
        {
            name = name.Trim();

            string? problem = CheckName(name);
            if (problem != null) return new(false, problem, "name");
            if (!IsRole(role)) return new(false, "Choose a role", "role");

            problem = PinService.CheckRules(pin);
            if (problem != null) return new(false, problem, "pin");

            if (_repo.NameExists(name)) return new(false, "That name is already taken", "name");

            try
            {
                _repo.Add(name, role, PinHasher.Hash(pin));
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return new(false, "That name is already taken", "name");
            }

            return new(true, $"{name} was added.");
        }

        public StaffResult UpdateStaff(int id, string name, string role)
        {
            name = name.Trim();

            string? problem = CheckName(name);
            if (problem != null) return new(false, problem, "name");
            if (!IsRole(role)) return new(false, "Choose a role", "role");

            var target = _repo.Get(id);
            if (target == null) return new(false, "Staff member not found.");

            if (_repo.NameExists(name, id)) return new(false, "That name is already taken", "name");

            if (target.IsManager && target.IsActive && role != "Manager" && _repo.ActiveManagerCount(id) == 0)
                return new(false, "There must be at least one active manager", "role");

            try
            {
                _repo.Update(id, name, role);
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                return new(false, "That name is already taken", "name");
            }

            if (StaffSession.Current?.Id == id) StaffSession.Current = _repo.Get(id);
            return new(true, $"{name} was updated.");
        }

        public StaffResult ResetPin(int id, string pin)
        {
            string? problem = PinService.CheckRules(pin);
            if (problem != null) return new(false, problem, "pin");

            var target = _repo.Get(id);
            if (target == null) return new(false, "Staff member not found.");

            _repo.SetPin(id, PinHasher.Hash(pin));
            return new(true, $"PIN reset for {target.Name}.");
        }

        public StaffResult SetActive(int id, bool active, int actingId)
        {
            var target = _repo.Get(id);
            if (target == null) return new(false, "Staff member not found.");

            if (!active)
            {
                if (id == actingId)
                    return new(false, "You can't deactivate your own account while you're signed in.");
                if (target.IsManager && _repo.ActiveManagerCount(id) == 0)
                    return new(false, "There must be at least one active manager.");
            }

            _repo.SetActive(id, active);
            ShiftService.RaiseChanged();   // an open shift may have just been ended

            return new(true, active
                ? $"{target.Name} can sign in again."
                : $"{target.Name} was deactivated and can no longer sign in.");
        }

        public StaffResult ChangeOwnPin(int id, string current, string next)
        {
            string? problem = PinService.CheckRules(next);
            if (problem != null) return new(false, problem, "pin");

            var check = SignIn(id, current);
            if (check.Result == PinResult.Locked)
                return new(false, $"Too many wrong attempts. Try again in {PinService.Describe(check.LockFor)}.", "current");
            if (check.Result == PinResult.Wrong)
                return new(false, $"Incorrect PIN. {check.AttemptsLeft} attempt(s) left.", "current");

            _repo.SetPin(id, PinHasher.Hash(next));
            return new(true, "Your PIN was changed.");
        }

        // ---------- Signing in (each person has their own lockout) ----------
        private static TimeSpan? LockLeft(StaffAuth auth)
        {
            if (auth.LockedUntilUtc == null) return null;

            var left = auth.LockedUntilUtc.Value - DateTime.UtcNow;
            return left > TimeSpan.Zero ? left : null;
        }

        public SignInResult SignIn(int staffId, string pin)
        {
            var auth = _repo.GetAuth(staffId);
            if (auth == null || !auth.Active)
                return new SignInResult(PinResult.Wrong, null, 0, TimeSpan.Zero);

            var locked = LockLeft(auth);
            if (locked != null)
                return new SignInResult(PinResult.Locked, null, 0, locked.Value);

            if (PinHasher.Matches(pin, auth.Hash))
            {
                _repo.ResetFailures(staffId);
                return new SignInResult(PinResult.Ok, _repo.Get(staffId), 0, TimeSpan.Zero);
            }

            int failures = auth.Failed + 1;

            if (failures % AttemptsPerRound == 0)
            {
                int round = failures / AttemptsPerRound;                      // 1, 2, 3 ...
                int minutes = Math.Min(15, 1 << Math.Min(round - 1, 4));      // 1, 2, 4, 8, 15
                var lockFor = TimeSpan.FromMinutes(minutes);

                _repo.RecordFailure(staffId, failures, DateTime.UtcNow.Add(lockFor));
                return new SignInResult(PinResult.Locked, null, 0, lockFor);
            }

            _repo.RecordFailure(staffId, failures, null);
            return new SignInResult(PinResult.Wrong, null, AttemptsPerRound - failures % AttemptsPerRound, TimeSpan.Zero);
        }
    }
}