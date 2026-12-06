namespace JobHunting.Application.Services.Service;

// One ordered catalog serves the API and external search. Add new entries or aliases here.
internal static class CareerSuggestionCatalog
{
    internal sealed record Entry(string Name, string[] Aliases, string[] Roles);

    internal static readonly Entry[] Courses =
    [
        new("Information Technology", ["IT", "BSIT", "BS IT", "BS in IT", "BS Information Technology", "BS in Information Technology", "Bachelor of Science in Information Technology"],
            ["Software Developer", "Backend Developer", "QA", "IT Support", "Data Analyst", "Frontend Developer", "QA Tester"]),
        new("Computer Science", ["CS", "BSCS", "BS in CS", "BS Computer Science", "BS in Computer Science", "Bachelor of Science in Computer Science"],
            ["Software Developer", "Backend Developer", "QA", "IT Support", "Data Analyst", "Frontend Developer", "QA Tester"]),
        new("Accounting", ["BSA", "BS Accountancy", "Bachelor of Science in Accountancy", "Accountancy"],
            ["Accounting", "Bookkeeping", "Audit", "Accounting Assistant", "Bookkeeper", "Audit Associate"]),
        new("Marketing", ["BS Marketing", "Marketing Management"],
            ["Marketing", "Digital Marketing", "Content Marketing", "Marketing Assistant", "Content Specialist"]),
        new("Business Administration", ["Business", "BSBA", "Business Management"],
            ["Business Analyst", "Operations", "Sales", "Operations Associate", "Sales Associate"]),
        new("Nursing", ["BSN", "BS Nursing"],
            ["Staff Nurse", "Clinical Assistant", "Healthcare Assistant"]),
        new("Education", ["Teaching", "BSEd", "BEEd"],
            ["Teacher", "Teaching Assistant", "Learning Specialist"])
    ];

    internal static readonly Entry[] Industries =
    [
        new("Technology", ["Tech", "Information Technology", "IT"],
            ["Software Developer", "QA Tester", "IT Support", "Data Analyst"]),
        new("Healthcare", ["Health Care", "Medical"],
            ["Staff Nurse", "Medical Technologist", "Healthcare Assistant"]),
        new("Finance", ["Financial Services", "Banking"],
            ["Financial Analyst", "Accounting Assistant", "Bookkeeper"]),
        new("Marketing", ["Advertising", "Digital Marketing"],
            ["Digital Marketing", "Brand Associate", "Content Specialist"]),
        new("Hospitality", ["Hotel", "Tourism"],
            ["Front Desk Associate", "Guest Relations", "Hotel Operations"]),
        new("Education", ["Teaching", "Learning"],
            ["Teacher", "Teaching Assistant", "Learning Specialist"]),
        new("Business", ["Business Operations"],
            ["Business Analyst", "Operations", "Sales"]),
        new("Construction", ["Built Environment"],
            ["Civil Engineer", "Site Engineer", "Quantity Surveyor"])
    ];
}
