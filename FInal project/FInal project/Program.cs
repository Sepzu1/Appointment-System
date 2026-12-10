using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

namespace AppointmentSystem
{
    interface IDisplayable
    {
        void Display();
    }

    enum UserRole
    {
        Customer,
        Staff,
        Admin
    }

    enum AppointmentStatus
    {
        Waiting,
        InConsultation,
        Completed,
        NoShow,
        Cancelled
    }

    enum Gender
    {
        Male,
        Female
    }

    class User
    {
        public string Username { get; set; }
        public string Password { get; set; }
        public UserRole Role { get; set; }
        public string? PatientId { get; set; }

        public User(string username, string password, UserRole role, string? patientId = null)
        {
            Username = username;
            Password = password;
            Role = role;
            PatientId = patientId;
        }
    }

    abstract class Person
    {
        private string name = "";
        private Gender gender;
        private int age;
        private string contactNumber;

        public string Name
        {
            get { return name; }
            set { name = ToProperName(value); }
        }

        public Gender Gender
        {
            get { return gender; }
            set { gender = value; }
        }

        public int Age
        {
            get { return age; }
            set
            {
                if (value > 0 && value < 120)
                    age = value;
            }
        }

        public string ContactNumber
        {
            get { return contactNumber; }
            set { contactNumber = value; }
        }

        public Person(string name, Gender gender, int age, string contactNumber)
        {
            Name = name;
            this.gender = gender;
            Age = age;
            this.contactNumber = contactNumber;
        }

        public static string ToProperName(string input)
        {
            if (input == null) return "";

            string cleaned = string.Join(" ", input.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            char[] letters = cleaned.ToLower().ToCharArray();
            bool capitalizeNext = true;

            for (int i = 0; i < letters.Length; i++)
            {
                if (capitalizeNext && char.IsLetter(letters[i]))
                    letters[i] = char.ToUpper(letters[i]);

                capitalizeNext = (letters[i] == ' ' || letters[i] == '-' || letters[i] == '\'');
            }
            return new string(letters);
        }

        public abstract string GetDetails();
    }

    class Patient : Person, IDisplayable
    {
        public string PatientId { get; private set; }

        public Patient(string patientId, string name, Gender gender, int age, string contactNumber)
            : base(name, gender, age, contactNumber)
        {
            PatientId = patientId;
        }

        public override string GetDetails()
        {
            return PatientId + " | " + Name + " | " + Gender + " | Age: " + Age + " | Contact: " + ContactNumber;
        }

        public void Display()
        {
            Console.WriteLine(" " + GetDetails());
        }
    }

    class TimeSlot
    {
        public int Number { get; private set; }
        public TimeSpan Time { get; private set; }
        public bool IsBooked { get; private set; }

        public TimeSlot(int number, TimeSpan time)
        {
            Number = number;
            Time = time;
            IsBooked = false;
        }

        public bool Book()
        {
            if (IsBooked) return false;
            IsBooked = true;
            return true;
        }

        public void Release()
        {
            IsBooked = false;
        }

        public string GetTimeText()
        {
            return DateTime.Today.Add(Time).ToString("h:mm tt", CultureInfo.InvariantCulture);
        }
    }

    class Schedule
    {
        private const int StartHour = 9;
        private const int SlotMinutes = 40;
        private const int SlotsPerDay = 10;

        private Dictionary<DateTime, List<TimeSlot>> days = new Dictionary<DateTime, List<TimeSlot>>();

        public bool IsWorkingDay(DateTime date)
        {
            return date.DayOfWeek != DayOfWeek.Saturday && date.DayOfWeek != DayOfWeek.Sunday;
        }

        public List<TimeSlot> GetSlots(DateTime date)
        {
            date = date.Date;

            if (!days.ContainsKey(date))
            {
                List<TimeSlot> list = new List<TimeSlot>();
                for (int i = 0; i < SlotsPerDay; i++)
                {
                    TimeSpan time = TimeSpan.FromHours(StartHour) + TimeSpan.FromMinutes(i * SlotMinutes);
                    list.Add(new TimeSlot(i + 1, time));
                }
                days[date] = list;
            }
            return days[date];
        }

        public TimeSlot? FindNextFreeSlot(DateTime from, out DateTime date)
        {
            DateTime day = from.Date;

            for (int i = 0; i < 60; i++)
            {
                if (IsWorkingDay(day))
                {
                    foreach (TimeSlot slot in GetSlots(day))
                    {
                        if (!slot.IsBooked && day.Add(slot.Time) >= from)
                        {
                            date = day;
                            return slot;
                        }
                    }
                }
                day = day.AddDays(1);
            }

            date = from.Date;
            return null;
        }
    }

    abstract class Appointment : IDisplayable
    {
        public string AppointmentId { get; private set; }
        public Patient Patient { get; private set; }
        public string Service { get; private set; }
        public DateTime Date { get; private set; }
        public TimeSlot Slot { get; private set; }
        public AppointmentStatus Status { get; private set; }

        public string QueueNumber
        {
            get { return "Q-" + Slot.Number.ToString("000"); }
        }

        protected Appointment(string appointmentId, Patient patient, string service,
                              DateTime date, TimeSlot slot,
                              AppointmentStatus status = AppointmentStatus.Waiting)
        {
            AppointmentId = appointmentId;
            Patient = patient;
            Service = service;
            Date = date.Date;
            Slot = slot;
            Status = status;
        }

        public bool IsActive
        {
            get { return Status == AppointmentStatus.Waiting || Status == AppointmentStatus.InConsultation; }
        }

        public bool CanChangeTo(AppointmentStatus newStatus)
        {
            switch (Status)
            {
                case AppointmentStatus.Waiting:
                    return newStatus == AppointmentStatus.InConsultation ||
                           newStatus == AppointmentStatus.NoShow ||
                           newStatus == AppointmentStatus.Cancelled;
                case AppointmentStatus.InConsultation:
                    return newStatus == AppointmentStatus.Completed;
                default:
                    return false;
            }
        }

        public bool UpdateStatus(AppointmentStatus newStatus)
        {
            if (!CanChangeTo(newStatus)) return false;

            Status = newStatus;

            if (newStatus == AppointmentStatus.NoShow || newStatus == AppointmentStatus.Cancelled)
                Slot.Release();

            return true;
        }

        public string GetStatusText()
        {
            switch (Status)
            {
                case AppointmentStatus.InConsultation: return "In Consultation";
                case AppointmentStatus.NoShow: return "No-Show";
                default: return Status.ToString();
            }
        }

        public abstract string GetTypeLabel();

        public void Display()
        {
            Console.WriteLine(" " + AppointmentId + " | " + QueueNumber + " | " + Patient.Name +
                              " | " + Service + " | " + GetTypeLabel() + " | " + Status);
        }
    }

    class ScheduledAppointment : Appointment
    {
        public ScheduledAppointment(string appointmentId, Patient patient, string service,
                                    DateTime date, TimeSlot slot,
                                    AppointmentStatus status = AppointmentStatus.Waiting)
            : base(appointmentId, patient, service, date, slot, status)
        {
        }

        public override string GetTypeLabel()
        {
            return Date.ToString("MM-dd-yyyy") + " " + Slot.GetTimeText();
        }
    }

    class WalkInAppointment : Appointment
    {
        public DateTime ArrivalTime { get; private set; }

        public WalkInAppointment(string appointmentId, Patient patient, string service,
                                 DateTime date, TimeSlot slot,
                                 DateTime? arrivalTime = null,
                                 AppointmentStatus status = AppointmentStatus.Waiting)
            : base(appointmentId, patient, service, date, slot, status)
        {
            ArrivalTime = arrivalTime ?? DateTime.Now;
        }

        public override string GetTypeLabel()
        {
            return "Walk-in " + Date.ToString("MM-dd-yyyy") + " " + Slot.GetTimeText();
        }
    }

    static class FileHandler
    {
        private static readonly string folder = Path.Combine(AppContext.BaseDirectory, "data");
        private static readonly string patientsFile = Path.Combine(folder, "patients.txt");
        private static readonly string appointmentsFile = Path.Combine(folder, "appointments.txt");
        private static readonly string usersFile = Path.Combine(folder, "users.txt");

        public static bool SaveUsers(List<User> users)
        {
            try
            {
                Directory.CreateDirectory(folder);
                List<string> lines = new List<string> { "Username|Password|Role|PatientId" };
                foreach (User u in users)
                {
                    lines.Add(string.Join("|", u.Username, u.Password, u.Role.ToString(), u.PatientId ?? ""));
                }
                File.WriteAllLines(usersFile, lines);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        public static List<User> LoadUsers()
        {
            List<User> list = new List<User>();
            if (!File.Exists(usersFile))
            {
                list.Add(new User("admin", "admin123", UserRole.Admin));
                list.Add(new User("staff", "staff123", UserRole.Staff));
                SaveUsers(list);
                return list;
            }

            try
            {
                string[] lines = File.ReadAllLines(usersFile);
                for (int i = 1; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    string[] f = lines[i].Split('|');
                    if (f.Length < 3) continue;

                    if (Enum.TryParse(f[2], out UserRole role))
                    {
                        string? pid = f.Length >= 4 && !string.IsNullOrWhiteSpace(f[3]) ? f[3] : null;
                        list.Add(new User(f[0], f[1], role, pid));
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            return list;
        }

        public static bool SavePatients(List<Patient> patients)
        {
            try
            {
                Directory.CreateDirectory(folder);

                List<string> lines = new List<string>();
                lines.Add("PatientId|Name|Gender|Age|ContactNumber");

                foreach (Patient p in patients)
                {
                    lines.Add(string.Join("|",
                        p.PatientId,
                        Clean(p.Name),
                        p.Gender.ToString(),
                        p.Age.ToString(),
                        Clean(p.ContactNumber)));
                }

                File.WriteAllLines(patientsFile, lines);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        public static bool SaveAppointments(List<Appointment> appointments)
        {
            try
            {
                Directory.CreateDirectory(folder);

                List<string> lines = new List<string>();
                lines.Add("AppointmentId|PatientId|Service|Type|Date|SlotNumber|Status|ArrivalTime");

                foreach (Appointment a in appointments)
                {
                    string type = "Scheduled";
                    string arrival = "";

                    WalkInAppointment? walkIn = a as WalkInAppointment;
                    if (walkIn != null)
                    {
                        type = "WalkIn";
                        arrival = walkIn.ArrivalTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                    }

                    lines.Add(string.Join("|",
                        a.AppointmentId,
                        a.Patient.PatientId,
                        Clean(a.Service),
                        type,
                        a.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        a.Slot.Number.ToString(),
                        a.Status.ToString(),
                        arrival));
                }

                File.WriteAllLines(appointmentsFile, lines);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        public static List<Patient> LoadPatients()
        {
            List<Patient> list = new List<Patient>();
            if (!File.Exists(patientsFile)) return list;

            try
            {
                string[] lines = File.ReadAllLines(patientsFile);

                for (int i = 1; i < lines.Length; i++)
                {
                    if (lines[i].Trim() == "") continue;

                    string[] f = lines[i].Split('|');
                    if (f.Length < 5) continue;

                    Gender gender;
                    int age;
                    if (!Enum.TryParse(f[2], out gender) || !Enum.IsDefined(typeof(Gender), gender)) continue;
                    if (!int.TryParse(f[3], out age)) continue;

                    list.Add(new Patient(f[0], f[1], gender, age, f[4]));
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            return list;
        }

        public static List<Appointment> LoadAppointments(List<Patient> patients, Schedule schedule)
        {
            List<Appointment> list = new List<Appointment>();
            if (!File.Exists(appointmentsFile)) return list;

            try
            {
                string[] lines = File.ReadAllLines(appointmentsFile);

                for (int i = 1; i < lines.Length; i++)
                {
                    if (lines[i].Trim() == "") continue;

                    string[] f = lines[i].Split('|');
                    if (f.Length < 8) continue;

                    string patientId = f[1];
                    Patient? patient = patients.FirstOrDefault(p => p.PatientId == patientId);
                    if (patient == null) continue;

                    DateTime date;
                    int slotNumber;
                    AppointmentStatus status;
                    if (!DateTime.TryParseExact(f[4], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)) continue;
                    if (!int.TryParse(f[5], out slotNumber)) continue;
                    if (!Enum.TryParse(f[6], out status) || !Enum.IsDefined(typeof(AppointmentStatus), status)) continue;

                    List<TimeSlot> slots = schedule.GetSlots(date);
                    if (slotNumber < 1 || slotNumber > slots.Count) continue;
                    TimeSlot slot = slots[slotNumber - 1];

                    Appointment appt;
                    if (f[3] == "WalkIn")
                    {
                        DateTime arrival;
                        DateTime? arrivalTime = null;
                        if (DateTime.TryParseExact(f[7], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out arrival))
                            arrivalTime = arrival;

                        appt = new WalkInAppointment(f[0], patient, f[2], date, slot, arrivalTime, status);
                    }
                    else
                    {
                        appt = new ScheduledAppointment(f[0], patient, f[2], date, slot, status);
                    }

                    if (status != AppointmentStatus.NoShow && status != AppointmentStatus.Cancelled)
                        slot.Book();

                    list.Add(appt);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            return list;
        }

        private static string Clean(string value)
        {
            if (value == null) return "";
            return value.Replace("|", "");
        }
    }

    class Program
    {
        static List<User> users = new List<User>();
        static List<Patient> patients = new List<Patient>();
        static List<Appointment> appointments = new List<Appointment>();
        static Schedule schedule = new Schedule();
        static int patientCounter = 0;
        static int appointmentCounter = 0;
        static User? currentUser = null;

        static readonly bool UseCurrentTime = false;
        static readonly string[] services = { "Doctor Consultation", "HIV Testing" };

        static void Main(string[] args)
        {
            LoadData();

            while (true)
            {
                currentUser = LoginMenu();
                if (currentUser == null) break;

                bool loggedIn = true;
                while (loggedIn)
                {
                    ShowRoleMenu();
                    string choice = Console.ReadLine()?.Trim() ?? "";
                    loggedIn = HandleRoleChoice(choice);
                }
            }

            Console.WriteLine("\nThank you for using the Wellness Center Appointment & Smart Queue System.");
        }

        static User? LoginMenu()
        {
            while (true)
            {
                ShowHeader("WELCOME TO WELLNESS CENTER");
                Console.WriteLine(" [1] Login");
                Console.WriteLine(" [2] Register New Customer Account");
                Console.WriteLine(" [0] Exit Application");
                PrintLine('=', 42);

                int choice = AskChoice(" Enter choice: ", 0, 2);
                if (choice == 0) return null;

                if (choice == 2)
                {
                    RegisterCustomerAccount();
                    continue;
                }

                ShowHeader("LOGIN");
                Console.Write(" Username: ");
                string username = Console.ReadLine()?.Trim() ?? "";
                Console.Write(" Password: ");
                string password = ReadPassword();

                User? matchedUser = users.FirstOrDefault(u =>
                    u.Username.Equals(username, StringComparison.OrdinalIgnoreCase) &&
                    u.Password == password);

                if (matchedUser != null)
                {
                    // Ensure Customer account always has an associated PatientId
                    if (matchedUser.Role == UserRole.Customer && string.IsNullOrEmpty(matchedUser.PatientId))
                    {
                        EnsureCustomerPatientProfile(matchedUser);
                    }

                    Console.WriteLine($"\n\n Login successful! Welcome, {matchedUser.Username} ({matchedUser.Role}).");
                    Thread.Sleep(1200);
                    return matchedUser;
                }

                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("\n\n Invalid username or password.");
                Console.ResetColor();
                Pause();
            }
        }

        static void EnsureCustomerPatientProfile(User user)
        {
            // First check if a patient profile already exists with username or proper name
            string properName = Person.ToProperName(user.Username);
            Patient? existing = patients.FirstOrDefault(p => p.Name.Equals(properName, StringComparison.OrdinalIgnoreCase));

            if (existing != null)
            {
                user.PatientId = existing.PatientId;
            }
            else
            {
                // Create a default patient profile for legacy or unlinked accounts
                patientCounter++;
                string newId = "P-" + patientCounter.ToString("000");
                Patient p = new Patient(newId, properName, Gender.Male, 25, "09000000000");
                patients.Add(p);
                user.PatientId = newId;
                SaveAll();
            }

            FileHandler.SaveUsers(users);
        }

        static void RegisterCustomerAccount()
        {
            ShowHeader("REGISTER CUSTOMER ACCOUNT");

            string username;
            while (true)
            {
                int top = Console.CursorTop;
                Console.Write(" Username: ");
                username = Console.ReadLine()?.Trim() ?? "";
                if (username == "0") return;

                if (string.IsNullOrWhiteSpace(username))
                {
                    WarnAndClear(" Username cannot be empty.", top);
                    continue;
                }

                if (users.Any(u => u.Username.Equals(username, StringComparison.OrdinalIgnoreCase)))
                {
                    WarnAndClear($" Username '{username}' is already taken.", top);
                    continue;
                }
                break;
            }

            Console.Write(" Password: ");
            string password = ReadPassword();
            Console.WriteLine();

            string name;
            while (true)
            {
                int top = Console.CursorTop;
                Console.Write(" Full Name: ");
                name = Console.ReadLine()?.Trim() ?? "";
                if (name == "0") return;

                if (string.IsNullOrWhiteSpace(name))
                {
                    WarnAndClear(" Name cannot be empty.", top);
                    continue;
                }

                string properName = Person.ToProperName(name);
                Patient? existing = patients.FirstOrDefault(p => p.Name.Equals(properName, StringComparison.OrdinalIgnoreCase));
                if (existing != null)
                {
                    WarnAndClear(" " + properName + " is already registered as patient " + existing.PatientId + ".", top);
                    continue;
                }

                name = properName;
                break;
            }

            Gender gender;
            int genderTop;
            while (true)
            {
                genderTop = Console.CursorTop;
                Console.Write(" Gender [1] Male  [2] Female: ");
                string input = Console.ReadLine()?.Trim() ?? "";
                if (input == "0") return;
                if (input == "1") { gender = Gender.Male; break; }
                if (input == "2") { gender = Gender.Female; break; }
                WarnAndClear(" Please enter 1 for Male or 2 for Female.", genderTop);
            }

            Console.SetCursorPosition(0, genderTop);
            Console.Write((" Gender: " + gender).PadRight(Console.WindowWidth - 1));
            Console.SetCursorPosition(0, genderTop + 1);

            int age;
            while (true)
            {
                int top = Console.CursorTop;
                Console.Write(" Age: ");
                string input = Console.ReadLine()?.Trim() ?? "";
                if (input == "0") return;
                if (int.TryParse(input, out age) && age > 0 && age < 120) break;
                WarnAndClear(" Please enter a valid age (1-119).", top);
            }

            string contact;
            while (true)
            {
                int top = Console.CursorTop;
                Console.Write(" Contact Number (11 digits): ");
                contact = Console.ReadLine()?.Trim() ?? "";
                if (contact == "0") return;
                if (IsValidContact(contact)) break;
                WarnAndClear(" Invalid number. It must be exactly 11 digits (numbers only), e.g. 09123456789.", top);
            }

            patientCounter++;
            string id = "P-" + patientCounter.ToString("000");
            Patient newPatient = new Patient(id, name, gender, age, contact);
            patients.Add(newPatient);

            users.Add(new User(username, password, UserRole.Customer, id));

            FileHandler.SaveUsers(users);
            SaveAll();

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"\n Account '{username}' and patient profile ({id}) created successfully!");
            Console.ResetColor();
            Pause();
        }

        static string ReadPassword()
        {
            string pass = "";
            while (true)
            {
                ConsoleKeyInfo key = Console.ReadKey(true);
                if (key.Key == ConsoleKey.Enter) break;
                if (key.Key == ConsoleKey.Backspace)
                {
                    if (pass.Length > 0)
                    {
                        pass = pass.Substring(0, pass.Length - 1);
                        Console.Write("\b \b");
                    }
                }
                else if (!char.IsControl(key.KeyChar))
                {
                    pass += key.KeyChar;
                    Console.Write("*");
                }
            }
            return pass;
        }

        static void ShowRoleMenu()
        {
            ShowHeader($"WELLNESS CENTER - {currentUser?.Role.ToString().ToUpper()} PANEL");
            Console.WriteLine($" Logged in as: {currentUser?.Username}\n");

            if (currentUser?.Role == UserRole.Customer)
            {
                Console.WriteLine(" [1] Book Appointment");
                Console.WriteLine(" [2] View Today's Queue");
                Console.WriteLine(" [0] Logout");
            }
            else if (currentUser?.Role == UserRole.Staff)
            {
                Console.WriteLine(" [1] View / Search Appointments");
                Console.WriteLine(" [2] View Patient Queue");
                Console.WriteLine(" [3] Update Queue Status");
                Console.WriteLine(" [4] Cancel Appointment");
                Console.WriteLine(" [0] Logout");
            }
            else if (currentUser?.Role == UserRole.Admin)
            {
                Console.WriteLine(" [1] View / Search Appointments");
                Console.WriteLine(" [2] View Patient Queue");
                Console.WriteLine(" [3] Update Queue Status");
                Console.WriteLine(" [4] Cancel Appointment");
                Console.WriteLine(" [5] Remove Patient from List");
                Console.WriteLine(" [6] Remove Appointment by Schedule");
                Console.WriteLine(" [7] Add Staff / Employee");
                Console.WriteLine(" [0] Logout");
            }
            PrintLine('=', 42);
            Console.Write(" Enter your choice: ");
        }

        static bool HandleRoleChoice(string choice)
        {
            if (currentUser == null) return false;

            if (currentUser.Role == UserRole.Customer)
            {
                switch (choice)
                {
                    case "1": BookAppointmentCustomer(); return true;
                    case "2": ViewPatientQueue(); return true;
                    case "0": return false;
                    default: InvalidChoice(); return true;
                }
            }
            else if (currentUser.Role == UserRole.Staff)
            {
                switch (choice)
                {
                    case "1": ViewSearchAppointments(); return true;
                    case "2": ViewPatientQueue(); return true;
                    case "3": UpdateQueueStatus(); return true;
                    case "4": CancelAppointment(); return true;
                    case "0": return false;
                    default: InvalidChoice(); return true;
                }
            }
            else if (currentUser.Role == UserRole.Admin)
            {
                switch (choice)
                {
                    case "1": ViewSearchAppointments(); return true;
                    case "2": ViewPatientQueue(); return true;
                    case "3": UpdateQueueStatus(); return true;
                    case "4": CancelAppointment(); return true;
                    case "5": RemovePatientFromList(); return true;
                    case "6": RemoveAppointmentBySchedule(); return true;
                    case "7": AddStaffOrEmployee(); return true;
                    case "0": return false;
                    default: InvalidChoice(); return true;
                }
            }

            return false;
        }

        static void BookAppointmentCustomer()
        {
            ShowHeader("BOOK APPOINTMENT");

            if (currentUser == null || string.IsNullOrEmpty(currentUser.PatientId))
            {
                Console.WriteLine(" Error: Your user account is not linked to a patient profile.");
                Pause();
                return;
            }

            Patient? patient = patients.FirstOrDefault(p => p.PatientId == currentUser.PatientId);
            if (patient == null)
            {
                Console.WriteLine(" Patient profile not found.");
                Pause();
                return;
            }

            Console.WriteLine(" Your Account Details:");
            patient.Display();

            RedrawBooking(patient);
            Console.WriteLine("\n Select service:");
            for (int i = 0; i < services.Length; i++)
                Console.WriteLine(" [" + (i + 1) + "] " + services[i]);
            Console.WriteLine(" [0] Back to main menu");
            int serviceChoice = AskChoice("\n Service: ", 0, services.Length);
            if (serviceChoice == 0) return;
            string service = services[serviceChoice - 1];

            RedrawBooking(patient, service);
            Console.WriteLine("\n Appointment type:");
            Console.WriteLine(" [1] Scheduled (pick a date and time slot)");
            Console.WriteLine(" [2] Walk-in (automatically given the next free slot)");
            Console.WriteLine(" [0] Back to main menu");
            int type = AskChoice("\n Type: ", 0, 2);
            if (type == 0) return;

            if (type == 1)
                BookScheduled(patient, service);
            else
                BookWalkIn(patient, service);
        }

        static void RemovePatientFromList()
        {
            ShowHeader("REMOVE PATIENT FROM LIST");

            if (patients.Count == 0)
            {
                Console.WriteLine(" No patients registered.");
                Pause();
                return;
            }

            Console.WriteLine(" Registered patients:");
            foreach (Patient p in patients)
                p.Display();

            Console.WriteLine("\n [0] Back to main menu");
            Console.Write("\n Enter Patient ID to remove: ");
            string idInput = Console.ReadLine()?.Trim() ?? "";
            if (idInput == "0") return;

            Patient? patient = FindPatient(idInput);
            if (patient == null)
            {
                Console.WriteLine(" Patient not found.");
                Pause();
                return;
            }

            ShowHeader("CONFIRM REMOVE PATIENT");
            patient.Display();
            Console.WriteLine("\n Are you sure you want to remove this patient?");
            Console.WriteLine(" Warning: All active appointments for this patient will also be removed.");
            Console.WriteLine(" [1] Yes, remove patient");
            Console.WriteLine(" [2] No, cancel");

            int confirm = AskChoice("\n Choice: ", 1, 2);
            if (confirm != 1)
            {
                Console.WriteLine("\n Operation cancelled.");
                Pause();
                return;
            }

            // Remove patient's appointments & release booked slots
            var patientAppts = appointments.Where(a => a.Patient.PatientId == patient.PatientId).ToList();
            foreach (var appt in patientAppts)
            {
                appt.Slot.Release();
                appointments.Remove(appt);
            }

            // Remove patient
            patients.Remove(patient);

            // Clear patient ID link from user accounts if linked
            User? linkedUser = users.FirstOrDefault(u => u.PatientId == patient.PatientId);
            if (linkedUser != null)
            {
                linkedUser.PatientId = null;
                FileHandler.SaveUsers(users);
            }

            SaveAll();

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"\n Patient {patient.PatientId} ({patient.Name}) was successfully removed.");
            Console.ResetColor();
            Pause();
        }

        static void RemoveAppointmentBySchedule()
        {
            ShowHeader("REMOVE APPOINTMENT BY SCHEDULE");

            if (appointments.Count == 0)
            {
                Console.WriteLine(" No appointments available to remove.");
                Pause();
                return;
            }

            DateTime? chosenDate = PickAppointmentDate("SELECT SCHEDULE DATE TO REMOVE APPOINTMENTS");
            if (chosenDate == null) return;

            DateTime date = chosenDate.Value;
            List<Appointment> dayAppts = appointments.Where(a => a.Date == date).OrderBy(a => a.QueueNumber).ToList();

            if (dayAppts.Count == 0)
            {
                Console.WriteLine(" No appointments found on this date.");
                Pause();
                return;
            }

            ShowHeader("APPOINTMENTS ON " + FormatLongDate(date).ToUpper(), TableWidth);
            for (int i = 0; i < dayAppts.Count; i++)
            {
                Appointment a = dayAppts[i];
                Console.WriteLine(" [" + (i + 1) + "] " + a.GetTypeLabel().PadRight(31) + a.QueueNumber.PadRight(7) +
                                  (a.Patient.Name + " (" + a.Patient.PatientId + ")").PadRight(26) + a.Service + " | Status: " + a.GetStatusText());
            }
            Console.WriteLine(" [0] Back to main menu");

            int pick = AskChoice("\n Select appointment to remove: ", 0, dayAppts.Count);
            if (pick == 0) return;

            Appointment target = dayAppts[pick - 1];

            ShowHeader("CONFIRM REMOVE APPOINTMENT");
            target.Display();
            Console.WriteLine("\n Are you sure you want to permanently delete this appointment?");
            Console.WriteLine(" [1] Yes, remove it");
            Console.WriteLine(" [2] No, cancel");

            int confirm = AskChoice("\n Choice: ", 1, 2);
            if (confirm != 1)
            {
                Console.WriteLine("\n Operation cancelled.");
                Pause();
                return;
            }

            target.Slot.Release();
            appointments.Remove(target);
            SaveAll();

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"\n Appointment {target.AppointmentId} for {target.Patient.Name} was successfully removed.");
            Console.ResetColor();
            Pause();
        }

        static void AddStaffOrEmployee()
        {
            ShowHeader("ADD STAFF / EMPLOYEE");

            string username;
            while (true)
            {
                int top = Console.CursorTop;
                Console.Write(" Enter new Username: ");
                username = Console.ReadLine()?.Trim() ?? "";
                if (username == "0") return;

                if (string.IsNullOrWhiteSpace(username))
                {
                    WarnAndClear(" Username cannot be empty.", top);
                    continue;
                }

                if (users.Any(u => u.Username.Equals(username, StringComparison.OrdinalIgnoreCase)))
                {
                    WarnAndClear($" Username '{username}' already exists.", top);
                    continue;
                }
                break;
            }

            Console.Write(" Enter Password: ");
            string password = ReadPassword();
            Console.WriteLine();

            Console.WriteLine("\n Select Role:");
            Console.WriteLine(" [1] Staff");
            Console.WriteLine(" [2] Admin");
            int roleChoice = AskChoice("\n Choice: ", 1, 2);
            UserRole newRole = roleChoice == 1 ? UserRole.Staff : UserRole.Admin;

            users.Add(new User(username, password, newRole));
            FileHandler.SaveUsers(users);

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"\n Account '{username}' successfully created as {newRole}!");
            Console.ResetColor();
            Pause();
        }

        static void InvalidChoice()
        {
            Console.WriteLine("\nInvalid choice. Please enter a valid option.");
            Thread.Sleep(1500);
        }

        static void BookScheduled(Patient patient, string service)
        {
            DateTime? dateInput = AskDate(patient, service);
            if (dateInput == null) return;
            DateTime date = dateInput.Value;
            string dateText = FormatLongDate(date);

            if (HasActiveBooking(patient, date))
            {
                RedrawBooking(patient, service, "Scheduled", date: dateText);
                Console.WriteLine("\n " + patient.Name + " already has an active appointment on this date.");
                Pause();
                return;
            }

            List<TimeSlot> slots = schedule.GetSlots(date);
            TimeSlot? chosen = null;
            string warning = "";

            while (chosen == null)
            {
                RedrawBooking(patient, service, "Scheduled", date: dateText);
                Console.WriteLine("\n Time slots:");
                for (int i = 0; i < slots.Count; i++)
                {
                    string state = slots[i].IsBooked ? "Booked" : "Available";
                    Console.WriteLine(" [" + (i + 1) + "] " + slots[i].GetTimeText() + "  - " + state);
                }
                Console.WriteLine(" [0] Back to main menu");
                if (warning != "") Console.WriteLine("\n " + warning);

                int pick = AskChoice("\n Choose a slot: ", 0, slots.Count);
                if (pick == 0) return;

                if (slots[pick - 1].IsBooked)
                {
                    warning = "That slot is already taken. Please choose another.";
                    continue;
                }
                chosen = slots[pick - 1];
            }

            RedrawBooking(patient, service, "Scheduled", date: dateText, time: chosen.GetTimeText());
            Console.WriteLine("\n Confirm booking?");
            Console.WriteLine(" [1] Yes");
            Console.WriteLine(" [2] No");
            int confirm = AskChoice("\n Choice: ", 1, 2);
            if (confirm != 1)
            {
                Console.WriteLine("\n Booking cancelled.");
                Pause();
                return;
            }

            chosen.Book();
            appointmentCounter++;
            string apptId = "A-" + appointmentCounter.ToString("000");

            Appointment appt = new ScheduledAppointment(apptId, patient, service, date, chosen);
            appointments.Add(appt);
            SaveAll();

            Console.WriteLine("\n Appointment booked successfully!");
            Console.WriteLine(" Appointment ID : " + apptId);
            Console.WriteLine(" Queue Number   : " + appt.QueueNumber);
            Pause();
        }

        static void BookWalkIn(Patient patient, string service)
        {
            DateTime from = UseCurrentTime ? DateTime.Now : DateTime.Today;
            DateTime date;
            TimeSlot? slot = schedule.FindNextFreeSlot(from, out date);

            if (slot == null)
            {
                RedrawBooking(patient, service, "Walk-in");
                Console.WriteLine("\n Sorry, there are no free slots available.");
                Pause();
                return;
            }

            RedrawBooking(patient, service, "Walk-in", date: FormatLongDate(date), time: slot.GetTimeText());

            if (date != DateTime.Today)
            {
                if (!schedule.IsWorkingDay(DateTime.Today))
                    Console.WriteLine("\n The clinic is closed today. This is the next available slot.");
                else
                    Console.WriteLine("\n No free slots are left today. This is the next available slot.");
            }

            if (HasActiveBooking(patient, date))
            {
                Console.WriteLine("\n " + patient.Name + " already has an active appointment on this date.");
                Pause();
                return;
            }

            Console.WriteLine("\n Confirm walk-in booking?");
            Console.WriteLine(" [1] Yes");
            Console.WriteLine(" [2] No");
            int confirm = AskChoice("\n Choice: ", 1, 2);
            if (confirm != 1)
            {
                Console.WriteLine("\n Cancelled.");
                Pause();
                return;
            }

            slot.Book();
            appointmentCounter++;
            string apptId = "A-" + appointmentCounter.ToString("000");

            Appointment appt = new WalkInAppointment(apptId, patient, service, date, slot);
            appointments.Add(appt);
            SaveAll();

            Console.WriteLine("\n Walk-in booked successfully!");
            Console.WriteLine(" Appointment ID : " + apptId);
            Console.WriteLine(" Queue Number   : " + appt.QueueNumber);
            Pause();
        }

        static DateTime? AskDate(Patient patient, string service)
        {
            DateTime thisMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            string monthWarning = "";

            while (true)
            {
                RedrawBooking(patient, service, "Scheduled");
                Console.WriteLine("\n Select month:");
                for (int i = 0; i < 3; i++)
                    Console.WriteLine(" [" + (i + 1) + "] " + thisMonth.AddMonths(i).ToString("MMMM yyyy", CultureInfo.InvariantCulture));
                Console.WriteLine(" [0] Back to main menu");
                if (monthWarning != "") Console.WriteLine("\n " + monthWarning);

                int m = AskChoice("\n Month: ", 0, 3);
                if (m == 0) return null;

                DateTime month = thisMonth.AddMonths(m - 1);
                string monthText = month.ToString("MMMM yyyy", CultureInfo.InvariantCulture);

                if (!HasAvailableDay(month))
                {
                    monthWarning = "No available dates left in " + monthText + ".";
                    continue;
                }
                monthWarning = "";

                string dayWarning = "";
                while (true)
                {
                    RedrawBooking(patient, service, "Scheduled", month: monthText);
                    Console.WriteLine();
                    ShowCalendar(month);
                    if (dayWarning != "") Console.WriteLine("\n " + dayWarning);

                    Console.Write("\n Enter the day number (0 to go back): ");
                    string input = Console.ReadLine()?.Trim() ?? "";

                    if (!int.TryParse(input, out int day))
                    {
                        dayWarning = "Please enter a day number shown on the calendar.";
                        continue;
                    }
                    if (day == 0) break;

                    if (day < 1 || day > DateTime.DaysInMonth(month.Year, month.Month))
                    {
                        dayWarning = "That day does not exist in " + monthText + ".";
                        continue;
                    }

                    DateTime date = new DateTime(month.Year, month.Month, day);
                    if (date < DateTime.Today)
                    {
                        dayWarning = "You cannot book a past date.";
                        continue;
                    }
                    if (!schedule.IsWorkingDay(date))
                    {
                        dayWarning = "The doctor does not work on weekends. Choose a day shown on the calendar.";
                        continue;
                    }
                    return date;
                }
            }
        }

        static bool HasAvailableDay(DateTime month)
        {
            int days = DateTime.DaysInMonth(month.Year, month.Month);
            for (int d = 1; d <= days; d++)
            {
                DateTime date = new DateTime(month.Year, month.Month, d);
                if (date >= DateTime.Today && schedule.IsWorkingDay(date))
                    return true;
            }
            return false;
        }

        static void ShowCalendar(DateTime month)
        {
            Console.WriteLine("  Mon  Tue  Wed  Thu  Fri");

            DateTime lastDay = new DateTime(month.Year, month.Month, DateTime.DaysInMonth(month.Year, month.Month));
            int offset = ((int)month.DayOfWeek + 6) % 7;
            DateTime weekStart = offset >= 5 ? month.AddDays(7 - offset) : month.AddDays(-offset);

            while (weekStart <= lastDay)
            {
                Console.Write(" ");
                for (int i = 0; i < 5; i++)
                {
                    DateTime d = weekStart.AddDays(i);
                    string cell;
                    if (d.Month != month.Month) cell = "";
                    else if (d < DateTime.Today) cell = "--";
                    else cell = d.Day.ToString();
                    Console.Write(" " + cell.PadRight(4));
                }
                Console.WriteLine();
                weekStart = weekStart.AddDays(7);
            }
            Console.WriteLine("\n  (-- = past date. Weekends are closed.)");
        }

        static void RedrawBooking(Patient patient, string? service = null, string? type = null,
                                  string? month = null, string? date = null, string? time = null)
        {
            ShowHeader("BOOK APPOINTMENT");
            Console.WriteLine(" Patient : " + patient.Name + " (" + patient.PatientId + ")");
            if (service != null) Console.WriteLine(" Service : " + service);
            if (type != null) Console.WriteLine(" Type    : " + type);
            if (month != null) Console.WriteLine(" Month   : " + month);
            if (date != null) Console.WriteLine(" Date    : " + date);
            if (time != null) Console.WriteLine(" Time    : " + time);
        }

        const int TableWidth = 102;

        static void ViewSearchAppointments()
        {
            while (true)
            {
                ShowHeader("VIEW / SEARCH APPOINTMENTS");
                Console.WriteLine(" [1] View all appointments");
                Console.WriteLine(" [2] View appointments by date");
                Console.WriteLine(" [3] Search by patient name or ID");
                Console.WriteLine(" [0] Back to main menu");

                int choice = AskChoice("\n Enter your choice: ", 0, 3);
                if (choice == 0) return;
                else if (choice == 1) ViewAllAppointments();
                else if (choice == 2) { if (ViewAppointmentsByDate()) return; }
                else { if (SearchAppointments()) return; }
            }
        }

        static void ViewAllAppointments()
        {
            ShowHeader("ALL APPOINTMENTS", TableWidth);

            if (appointments.Count == 0)
            {
                Console.WriteLine(" No appointments have been booked yet.");
                Pause();
                return;
            }

            PrintAppointmentTable(SortAppointments(appointments), true);
            Pause();
        }

        static bool ViewAppointmentsByDate()
        {
            DateTime? chosen = PickAppointmentDate("VIEW BY DATE");
            if (chosen == null) return true;

            DateTime date = chosen.Value;
            ShowHeader("APPOINTMENTS ON " + FormatLongDate(date).ToUpper(), TableWidth);
            PrintAppointmentTable(SortAppointments(appointments.Where(a => a.Date == date)));
            Pause();
            return false;
        }

        static DateTime? PickAppointmentDate(string title)
        {
            ShowHeader(title);

            List<DateTime> dates = appointments.Select(a => a.Date).Distinct().OrderBy(d => d).ToList();

            if (dates.Count == 0)
            {
                Console.WriteLine(" No appointments have been booked yet.");
                Pause();
                return null;
            }

            Console.WriteLine(" Dates with appointments:");
            for (int i = 0; i < dates.Count; i++)
            {
                int count = appointments.Count(a => a.Date == dates[i]);
                Console.WriteLine(" [" + (i + 1) + "] " + FormatLongDate(dates[i]) +
                                  "  (" + count + (count == 1 ? " appointment)" : " appointments)"));
            }
            Console.WriteLine(" [0] Back to main menu");

            int pick = AskChoice("\n Choose a date: ", 0, dates.Count);
            if (pick == 0) return null;
            return dates[pick - 1];
        }

        static bool SearchAppointments()
        {
            ShowHeader("SEARCH APPOINTMENTS");
            Console.WriteLine(" [0] Back to main menu");
            Console.Write("\n Enter patient name or ID: ");
            string input = Console.ReadLine()?.Trim() ?? "";
            if (input == "0") return true;
            if (input == "") return false;

            string idForm = NormalizeId("P", input);

            var results = appointments.Where(a =>
                a.Patient.PatientId == idForm ||
                a.Patient.Name.IndexOf(input, StringComparison.OrdinalIgnoreCase) >= 0);

            ShowHeader("SEARCH RESULTS FOR \"" + input + "\"", TableWidth);

            List<Appointment> sorted = SortAppointments(results);
            if (sorted.Count == 0)
            {
                Console.WriteLine(" No appointments found for \"" + input + "\".");
                Pause();
                return false;
            }

            PrintAppointmentTable(sorted);
            Pause();
            return false;
        }

        static List<Appointment> SortAppointments(IEnumerable<Appointment> list)
        {
            return list.OrderBy(a => a.Date).ThenBy(a => a.QueueNumber).ToList();
        }

        static void PrintAppointmentTable(List<Appointment> list, bool groupByDate = false)
        {
            Console.WriteLine(" " + "Patient ID".PadRight(11) + "Queue".PadRight(7) + "Patient".PadRight(17) +
                              "Service".PadRight(21) + "Schedule".PadRight(31) + "Status");
            PrintLine('-', TableWidth);

            DateTime? lastDate = null;

            foreach (Appointment a in list)
            {
                if (groupByDate && lastDate != a.Date)
                {
                    if (lastDate != null) Console.WriteLine();
                    int count = list.Count(x => x.Date == a.Date);

                    Console.ForegroundColor = ConsoleColor.White;
                    Console.WriteLine(" " + FormatLongDate(a.Date) + "  (" + count + (count == 1 ? " appointment)" : " appointments)"));
                    Console.ResetColor();
                    lastDate = a.Date;
                }

                string name = a.Patient.Name.Length > 15 ? a.Patient.Name.Substring(0, 15) : a.Patient.Name;

                Console.Write(" " + a.Patient.PatientId.PadRight(11) + a.QueueNumber.PadRight(7) + name.PadRight(17) +
                              a.Service.PadRight(21) + a.GetTypeLabel().PadRight(31));

                Console.ForegroundColor = StatusColor(a.Status);
                Console.WriteLine(a.GetStatusText());
                Console.ResetColor();
            }

            PrintLine('-', TableWidth);
            Console.WriteLine(" Total: " + list.Count + (list.Count == 1 ? " appointment" : " appointments"));
        }

        static ConsoleColor StatusColor(AppointmentStatus status)
        {
            switch (status)
            {
                case AppointmentStatus.Waiting: return ConsoleColor.Yellow;
                case AppointmentStatus.InConsultation: return ConsoleColor.Cyan;
                case AppointmentStatus.Completed: return ConsoleColor.Green;
                default: return ConsoleColor.Red;
            }
        }

        const int ConsultationMinutes = 30;
        const int BreakMinutes = 10;
        const int QueueWidth = 78;

        static void ViewPatientQueue()
        {
            DateTime date = GetClinicDay();

            while (true)
            {
                ShowQueue(date);
                if (currentUser?.Role != UserRole.Customer)
                {
                    Console.WriteLine(" [1] View queue for another date");
                    Console.WriteLine(" [0] Back to main menu");

                    int choice = AskChoice("\n Choice: ", 0, 1);
                    if (choice == 0) return;

                    DateTime? other = PickAppointmentDate("SELECT QUEUE DATE");
                    if (other == null) return;
                    date = other.Value;
                }
                else
                {
                    Pause();
                    return;
                }
            }
        }

        static DateTime GetClinicDay()
        {
            DateTime day = DateTime.Today;
            while (!schedule.IsWorkingDay(day))
                day = day.AddDays(1);
            return day;
        }

        static void ShowQueue(DateTime date, string? heading = null)
        {
            string title = heading ?? ((date == DateTime.Today ? "TODAY'S QUEUE - " : "QUEUE - ") + FormatLongDate(date).ToUpper());
            ShowHeader(title, QueueWidth);

            if (!schedule.IsWorkingDay(DateTime.Today) && date == GetClinicDay())
                Console.WriteLine(" The clinic is closed today. Showing the next clinic day.\n");

            List<Appointment> queue = appointments
                .Where(a => a.Date == date && a.Status != AppointmentStatus.Cancelled)
                .OrderBy(a => a.QueueNumber)
                .ToList();

            if (queue.Count == 0)
            {
                Console.WriteLine(" No patients in the queue for this date.\n");
                return;
            }

            Console.WriteLine(" " + "Queue No.".PadRight(11) + "Patient".PadRight(17) + "Service".PadRight(21) +
                              "Status".PadRight(17) + "Est. Wait");
            PrintLine('-', QueueWidth);

            for (int i = 0; i < queue.Count; i++)
            {
                Appointment a = queue[i];
                string name = a.Patient.Name.Length > 15 ? a.Patient.Name.Substring(0, 15) : a.Patient.Name;

                Console.Write(" " + a.QueueNumber.PadRight(11) + name.PadRight(17) + a.Service.PadRight(21));
                Console.ForegroundColor = StatusColor(a.Status);
                Console.Write(a.GetStatusText().PadRight(17));
                Console.ResetColor();
                Console.WriteLine(GetWaitText(queue, i));
            }

            PrintLine('-', QueueWidth);

            Appointment? serving = queue.FirstOrDefault(a => a.Status == AppointmentStatus.InConsultation);
            Appointment? next = queue.FirstOrDefault(a => a.Status == AppointmentStatus.Waiting);

            Console.WriteLine(" Now serving  : " + (serving == null ? "none" : serving.QueueNumber + " " + serving.Patient.Name));
            Console.WriteLine(" Next in line : " + (next == null ? "none" : next.QueueNumber + " " + next.Patient.Name));
            Console.WriteLine(" Waiting: " + queue.Count(a => a.Status == AppointmentStatus.Waiting) +
                              " | Completed: " + queue.Count(a => a.Status == AppointmentStatus.Completed) +
                              " | No-Show: " + queue.Count(a => a.Status == AppointmentStatus.NoShow));
            Console.WriteLine();
        }

        static string GetWaitText(List<Appointment> queue, int index)
        {
            Appointment a = queue[index];

            if (a.Status == AppointmentStatus.InConsultation) return "0 min";
            if (a.Status != AppointmentStatus.Waiting) return "-";

            int ahead = queue.Take(index).Count(x => x.IsActive);
            return (ahead * (ConsultationMinutes + BreakMinutes)) + " min";
        }

        static void UpdateQueueStatus()
        {
            DateTime today = GetClinicDay();
            string message = "";
            ConsoleColor messageColor = ConsoleColor.Green;

            while (true)
            {
                ShowQueue(today, "UPDATE QUEUE STATUS - " + FormatLongDate(today).ToUpper());

                List<Appointment> active = appointments
                    .Where(a => a.Date == today && a.IsActive)
                    .OrderBy(a => a.QueueNumber)
                    .ToList();

                if (message != "")
                {
                    Console.ForegroundColor = messageColor;
                    Console.WriteLine(" " + message + "\n");
                    Console.ResetColor();
                    message = "";
                }

                if (active.Count == 0)
                {
                    Console.WriteLine(" No patients are waiting or in consultation.");
                    Pause();
                    return;
                }

                Console.WriteLine(" Select a patient to update:");
                for (int i = 0; i < active.Count; i++)
                {
                    Console.WriteLine(" [" + (i + 1) + "] " + active[i].QueueNumber + "  " +
                                      active[i].Patient.Name + " (" + active[i].GetStatusText() + ")");
                }
                Console.WriteLine(" [0] Back to main menu");

                int pick = AskChoice("\n Choice: ", 0, active.Count);
                if (pick == 0) return;
                Appointment appt = active[pick - 1];

                ShowHeader("UPDATE QUEUE STATUS");
                Console.WriteLine(" Patient : " + appt.Patient.Name + " (" + appt.Patient.PatientId + ")");
                Console.WriteLine(" Queue   : " + appt.QueueNumber);
                Console.WriteLine(" Service : " + appt.Service);
                Console.WriteLine(" Status  : " + appt.GetStatusText());
                Console.WriteLine("\n Change status to:");

                AppointmentStatus newStatus;
                if (appt.Status == AppointmentStatus.Waiting)
                {
                    Console.WriteLine(" [1] In Consultation (call to the doctor)");
                    Console.WriteLine(" [2] No-Show (did not arrive)");
                    Console.WriteLine(" [0] Back to main menu");
                    int act = AskChoice("\n Choice: ", 0, 2);
                    if (act == 0) return;
                    newStatus = (act == 1) ? AppointmentStatus.InConsultation : AppointmentStatus.NoShow;
                }
                else
                {
                    Console.WriteLine(" [1] Completed (consultation finished)");
                    Console.WriteLine(" [0] Back to main menu");
                    int act = AskChoice("\n Choice: ", 0, 1);
                    if (act == 0) return;
                    newStatus = AppointmentStatus.Completed;
                }

                Appointment? current = active.FirstOrDefault(a => a.Status == AppointmentStatus.InConsultation);
                if (newStatus == AppointmentStatus.InConsultation && current != null)
                {
                    message = current.QueueNumber + " " + current.Patient.Name +
                              " is still in consultation. Complete that first.";
                    messageColor = ConsoleColor.Yellow;
                    continue;
                }

                if (appt.UpdateStatus(newStatus))
                {
                    SaveAll();
                    message = appt.QueueNumber + " " + appt.Patient.Name + " is now " + appt.GetStatusText() + ".";
                    if (newStatus == AppointmentStatus.NoShow)
                        message += " The " + appt.Slot.GetTimeText() + " slot is free again.";
                    messageColor = ConsoleColor.Green;
                }
                else
                {
                    message = "That status change is not allowed.";
                    messageColor = ConsoleColor.Yellow;
                }
            }
        }

        static void CancelAppointment()
        {
            string message = "";

            while (true)
            {
                ShowHeader("CANCEL APPOINTMENT", TableWidth);
                Console.WriteLine(" Search for the patient whose appointment you want to cancel.");
                Console.WriteLine(" [0] Back to main menu");

                if (message != "")
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("\n " + message);
                    Console.ResetColor();
                    message = "";
                }

                Console.Write("\n Enter patient name or ID: ");
                string input = Console.ReadLine()?.Trim() ?? "";
                if (input == "0") return;
                if (input == "")
                {
                    message = "Please enter a patient name or ID.";
                    continue;
                }

                string idForm = NormalizeId("P", input);

                List<Appointment> matches = SortAppointments(appointments.Where(a =>
                    a.Date >= DateTime.Today &&
                    a.CanChangeTo(AppointmentStatus.Cancelled) &&
                    (a.Patient.PatientId == idForm ||
                     a.Patient.Name.IndexOf(input, StringComparison.OrdinalIgnoreCase) >= 0)));

                if (matches.Count == 0)
                {
                    message = "No appointment that can be cancelled was found for \"" + input + "\".";
                    continue;
                }

                Appointment appt;
                if (matches.Count == 1)
                {
                    appt = matches[0];
                }
                else
                {
                    ShowHeader("CANCEL APPOINTMENT", TableWidth);
                    Console.WriteLine(" Appointments found for \"" + input + "\":\n");
                    for (int i = 0; i < matches.Count; i++)
                    {
                        Appointment m = matches[i];
                        Console.WriteLine(" [" + (i + 1) + "] " + m.GetTypeLabel().PadRight(31) + m.QueueNumber.PadRight(7) +
                                          (m.Patient.Name + " (" + m.Patient.PatientId + ")").PadRight(26) + m.Service);
                    }
                    Console.WriteLine(" [0] Back to main menu");

                    int pick = AskChoice("\n Choice: ", 0, matches.Count);
                    if (pick == 0) return;
                    appt = matches[pick - 1];
                }

                ShowHeader("CANCEL APPOINTMENT");
                Console.WriteLine(" Patient : " + appt.Patient.Name + " (" + appt.Patient.PatientId + ")");
                Console.WriteLine(" Service : " + appt.Service);
                Console.WriteLine(" Date    : " + FormatLongDate(appt.Date));
                Console.WriteLine(" Time    : " + appt.Slot.GetTimeText());
                Console.WriteLine(" Queue   : " + appt.QueueNumber);
                Console.WriteLine("\n Cancel this appointment?");
                Console.WriteLine(" [1] Yes, cancel it");
                Console.WriteLine(" [2] No, keep it");
                int confirm = AskChoice("\n Choice: ", 1, 2);

                if (confirm != 1)
                {
                    Console.WriteLine("\n The appointment was kept.");
                    Pause();
                    return;
                }

                appt.UpdateStatus(AppointmentStatus.Cancelled);
                SaveAll();

                Console.WriteLine("\n Appointment cancelled. The " + appt.Slot.GetTimeText() + " slot on " +
                                  FormatLongDate(appt.Date) + " is free again.");
                Pause();
                return;
            }
        }

        static void LoadData()
        {
            users = FileHandler.LoadUsers();
            patients = FileHandler.LoadPatients();
            appointments = FileHandler.LoadAppointments(patients, schedule);

            patientCounter = patients.Count == 0 ? 0 : patients.Max(p => IdNumber(p.PatientId));
            appointmentCounter = appointments.Count == 0 ? 0 : appointments.Max(a => IdNumber(a.AppointmentId));
        }

        static void SaveAll()
        {
            bool saved = FileHandler.SavePatients(patients) && FileHandler.SaveAppointments(appointments);

            if (!saved)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("\n Warning: the records could not be saved to the data files.");
                Console.ResetColor();
            }
        }

        static int IdNumber(string id)
        {
            int number;
            if (id != null && id.Length > 2 && int.TryParse(id.Substring(2), out number))
                return number;
            return 0;
        }

        static bool IsValidContact(string s)
        {
            return s.Length == 11 && s.All(c => c >= '0' && c <= '9');
        }

        static Patient? FindPatient(string input)
        {
            string id = NormalizeId("P", input);
            return patients.FirstOrDefault(p => p.PatientId == id);
        }

        static string FormatLongDate(DateTime date)
        {
            return date.ToString("MMMM d yyyy, dddd", CultureInfo.InvariantCulture);
        }

        static string NormalizeId(string prefix, string input)
        {
            string s = input.Trim().ToUpper().Replace("-", "").Replace(" ", "");
            if (s.StartsWith(prefix))
                s = s.Substring(prefix.Length);

            if (int.TryParse(s, out int number) && number > 0)
                return prefix + "-" + number.ToString("000");

            return input.Trim().ToUpper();
        }

        static void WarnAndClear(string warning, int top)
        {
            Console.WriteLine(warning);
            Console.Write(" Press Enter to try again...");
            Console.ReadLine();

            int bottom = Console.CursorTop;
            for (int i = top; i <= bottom; i++)
            {
                Console.SetCursorPosition(0, i);
                Console.Write(new string(' ', Console.WindowWidth - 1));
            }
            Console.SetCursorPosition(0, top);
        }

        static bool HasActiveBooking(Patient patient, DateTime date)
        {
            return appointments.Any(a => a.Patient == patient && a.Date == date.Date && a.IsActive);
        }

        static int AskChoice(string prompt, int min, int max)
        {
            while (true)
            {
                Console.Write(prompt);
                string input = Console.ReadLine() ?? "";
                if (int.TryParse(input, out int value) && value >= min && value <= max)
                    return value;
                Console.WriteLine(" Please enter a number from " + min + " to " + max + ".");
            }
        }

        static void ShowHeader(string title, int width = 42)
        {
            Console.Clear();
            PrintLine('=', width);
            Console.WriteLine(" " + title);
            PrintLine('=', width);
        }

        static void PrintLine(char c, int length)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine(new string(c, length));
            Console.ResetColor();
        }

        static void Pause()
        {
            Console.WriteLine("\n Press any key to return to the menu...");
            Console.ReadKey(true);
        }
    }
}
