### Sprint 4 - More desired functionality (December 2, 2026)
- **Added an EquipmentActivitiesPage (Alex)** This page was requested by the client. He requested there be a screen for an activity seleciton before seeing all available equipment modifications. This way you see all equipment modifications for a given activity, instead of all at once. This has database access, and lists the activities alphabetically. 🙂🙂🙂
- **Implemented Lock functionality on Equipment modifications (Alex)** Implemented lock functionality on equipment modifications. This makes it so an admin can lock equipment modifcations, meaning only an admin can edit or delete the equipment modification. This equipment modification can only be edited or deleted by a non admin user once it has been unlocked by an admin. 🙂🙂
- **Implemented Row Level Security to equipment_modifications table in Supabase (Alex)** Made sure that signed-in users can view all equipment modifications and that only admins can edit or delete locked ones. 🙂

- **Added image and animated GIF attachments to lesson plans (Joey):** Teachers can select or capture photos, choose GIFs, upload media to Supabase Storage, preview it on lesson plans, and replace or remove existing attachments. 🙂🙂🙂
- **Improved lesson media and sign-in error handling (Joey):** Added file validation and cleanup for uploaded media, and replaced raw sign-in and account-creation exception details with generic user-facing errors. 🙂🙂
- **Added an application security review (Joey):** Documented static security findings and release verification guidance in `security.md`. 🙂
- **Added image, GIF, and video support to drills (Gavin):** Added media options so drills can include visual and video materials. 🙂🙂🙂
- **Fixed drill creator attribution (Gavin):** Made the creator information display correctly for drills. 🙂🙂
- **Added school-level filtering for drills (Gavin):** Selecting a school level now limits the list to drills for that level. 🙂🙂
- **Started activity subcategory support (Gavin):** Added the initial subcategory model and Supabase table as a foundation for 
- **Added checkboxes to allow users to select multiple school levels when creating a new activity. (Rishi)**🙂🙂🙂
- **Added an Elementary category dropdown for Object Control Skills and Locomotor Movements.(Rishi)**🙂🙂🙂
- **Updated the Activities business logic to support saving activities across multiple school levels.(Rishi)**🙂🙂🙂
- **Added input validation to ensure an activity name and at least one school level are selected.(Rishi)**🙂🙂
- **Maintained alphabetical sorting (A–Z) and the existing Activities screen layout (Rishi)**🙂🙂
- **Preserved Supabase integration and existing Add/Delete functionality.(Rishi)**🙂🙂
- **Updated Lesson Plans to retrieve activities directly from Supabase instead of hard-coded lists. (Rishi)**🙂🙂🙂
- **Added activity-list refreshing so newly created activities can appear when creating lesson plans. (Rishi)**🙂🙂🙂
### Sprint 3 — UI Improvements and Feature Integration (November 2026)

- **Activities screen redesign (Rishikesh):** Updated the Activities workspace to follow the Lesson Plans visual style, including a consistent green-and-white theme, rounded cards, a search field, and a custom **New Activity** editor. This makes the screens easier to recognize and use together. 🙂
- **School-specific activity browsing:** Preserved the two elementary categories—**Object Control Skills** and **Locomotor Movements**—while Middle and High School use their own **Sports & Activities** lists. Activity search works within the selected category.
- **Alphabetical activity display (Rishikesh):** Prepared an A–Z, case-insensitive sorting change for the Activities list, so entries are easier to find after loading, searching, adding, or deleting. **Verify that this latest change has been committed to the repository.**
- **Shared design language:** Brought the Activities layout closer to the existing Lesson Plans experience, with matching action buttons, information cards, and editor interactions. 🙂
- **Better separation of responsibilities:** The Activities implementation uses `BusinessLogic`, `IDatabase`, `Database`, and `ErrorReporting` instead of keeping database operations directly in the page. This makes the code easier to maintain and debug. 🙂
- **Other feature screens:** The project contains Drills and Equipment Modifications pages. The Drills UI includes search, editing, steps, and delete controls; the Equipment Modifications UI includes activity selection and an entry form. These features still require team-level testing.
- **Consistent coding practices:** Added the team's `coding_standards.md` and `.editorconfig` files to document coding conventions and support C# formatting checks.
- **Switched UI design of EquipmentModifications page to match the Lesson Plans UI design (Alex)** This was requested by the client as he really liked that design and wanted all the pages to be more uniform 🙂🙂 
- **Implemented 3 new methods applicable to the equipment modifications page(Alex)** These were GetEquipmentModificationAsync(), DeleteEquipmentModificationsAsync(),and UpdateEquipmentModificationsAsync(). I also added the required buttons needed to perform these operations on the page, with functionality. 🙂🙂🙂
- **Fixed minor UI bugs with the Equipment Modifications page (Alex)** Some of the text in certain elements either looked a little off or was fitting properly. 🙂🙂
**Sprint 3 verification:** Confirm the alphabetical-sort and optional back-button cleanup changes are committed. Run an Android build and test Activities, Drills, Equipment, and Lesson Plans before treating the sprint as complete.

- **Teacher sign-in and account creation (Joey):** Added Supabase email-and-password sign-in and teacher account creation, with name and password validation and email confirmation handling.
- **Lesson plan management (Joey):** Added lesson plan browsing, search, school-level filtering, and forms to create and edit plans with activity, grade, date, duration, and objectives. Lesson plans are loaded from and saved to Supabase.
- **Lesson plan ownership and admin controls (Joey):** Recorded each plan’s creator and displayed creator names when available. Only a plan’s creator or an administrator can edit or delete a locked lesson plan.
