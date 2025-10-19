using System;
using System.Collections.Generic;
using System.Linq;

namespace UnivControl
{

    // 1) OperationResult 
    // Se piden propiedades con nombres especificos:
    // string, success: bool, data: dynamic
    public class OperationResult
    {
        public string message { get; set; } = "";
        public bool success { get; set; }
        public object? data { get; set; }

        public static OperationResult Ok(object? data = null, string message = "OK")
            => new OperationResult { success = true, message = message, data = data };

        public static OperationResult Fail(string message = "Error", object? data = null)
            => new OperationResult { success = false, message = message, data = data };
    }

    // 2) ENTIDADES DE DOMINIO (Herencia + Polimorfismo)

    public enum Modality
    {
        InPerson = 1,
        Distance = 2
    }

    public enum GradeType
    {
        Exam = 1,
        Practice = 2
    }

    public class GradeRecord
    {
        public GradeType Type { get; set; }
        public double Score { get; set; } // 0..100
        public DateTime Date { get; set; } = DateTime.Now;

        public override string ToString()
            => $"{Type,-8} = {Score,5:0.##}";
    }

    public abstract class Person
    {
        public string Id { get; set; } = "";     // matrícula/código
        public string Name { get; set; } = "";
    }

    public abstract class Student : Person
    {
        public Modality Modality { get; protected set; }
        protected readonly List<GradeRecord> _grades = new();

        public IReadOnlyList<GradeRecord> Grades => _grades;

        public OperationResult AddGrade(GradeType type, double score)
        {
            if (score < 0 || score > 100)
                return OperationResult.Fail("La calificación debe estar entre 0 y 100.");
            _grades.Add(new GradeRecord { Type = type, Score = score });
            return OperationResult.Ok(message: "Calificación registrada.");
        }

        // POLIMORFISMO: cada tipo de estudiante puede ponderar diferente
        public abstract double ComputeFinal();

        public virtual string ToLine()
            => $"{Id,-10} | {Name,-25} | {Modality,-10} | Final: {ComputeFinal():0.##}";
    }

    // Estudiante presencial: Ejamen 70%, Práctica 30%
    public class InPersonStudent : Student
    {
        public InPersonStudent() { Modality = Modality.InPerson; }

        public override double ComputeFinal()
        {
            double examAvg = _grades.Where(g => g.Type == GradeType.Exam).DefaultIfEmpty().Average(g => g?.Score ?? 0);
            double pracAvg = _grades.Where(g => g.Type == GradeType.Practice).DefaultIfEmpty().Average(g => g?.Score ?? 0);
            return examAvg * 0.70 + pracAvg * 0.30;
        }

        public override string ToLine() => base.ToLine();
    }

    // Estudiante a distancia: Examen 50%, Practica 50%
    public class DistanceStudent : Student
    {
        public DistanceStudent() { Modality = Modality.Distance; }

        public override double ComputeFinal()
        {
            double examAvg = _grades.Where(g => g.Type == GradeType.Exam).DefaultIfEmpty().Average(g => g?.Score ?? 0);
            double pracAvg = _grades.Where(g => g.Type == GradeType.Practice).DefaultIfEmpty().Average(g => g?.Score ?? 0);
            return examAvg * 0.50 + pracAvg * 0.50;
        }

        public override string ToLine() => base.ToLine();
    }

    // Grupo dentro de una Asignatura (sección)
    public class Group
    {
        public string Id { get; set; } = "";           // p.ej., "G1"
        public string Name { get; set; } = "";         // p.ej., "Grupo A"
        public string CourseName { get; set; } = "";   // p.ej., "Programación I"

        private readonly List<Student> _students = new();

        public IReadOnlyList<Student> Students => _students;

        public OperationResult AddStudent(Student s)
        {
            if (s == null) return OperationResult.Fail("Estudiante nulo.");
            if (_students.Any(x => x.Id.Equals(s.Id, StringComparison.OrdinalIgnoreCase)))
                return OperationResult.Fail($"Ya existe un estudiante con ID/matrícula {s.Id}.");
            _students.Add(s);
            return OperationResult.Ok(message: "Estudiante agregado al grupo.");
        }

        public OperationResult RegisterGrade(string studentId, GradeType type, double score)
        {
            var stu = _students.FirstOrDefault(x => x.Id.Equals(studentId, StringComparison.OrdinalIgnoreCase));
            if (stu == null) return OperationResult.Fail("Estudiante no encontrado en este grupo.");
            return stu.AddGrade(type, score);
        }

        public OperationResult ListGrades()
        {
            if (_students.Count == 0)
                return OperationResult.Ok(message: "No hay estudiantes en el grupo.", data: new List<string>());

            var lines = new List<string>();
            lines.Add($"Asignatura: {CourseName} | Grupo: {Name} (ID {Id})");
            lines.Add(new string('-', 70));
            lines.Add($"{"Matricula",-10} | {"Nombre",-25} | {"Modalidad",-10} | Final | Estado");
            lines.Add(new string('-', 70));

            foreach (var s in _students.OrderBy(x => x.Name))
            {
                double final = s.ComputeFinal();
                string estado = final >= 70 ? "APROBADO" : "REPROBADO";
                lines.Add($"{s.Id,-10} | {s.Name,-25} | {s.Modality,-10} | {final,5:0.##} | {estado}");

                if (s.Grades.Count > 0)
                {
                    lines.Add("   - Calificaciones:");
                    foreach (var g in s.Grades)
                        lines.Add($"     * {g}");
                }
                else
                {
                    lines.Add("   - Sin calificaciones registradas.");
                }
            }

            return OperationResult.Ok(data: lines);
        }

        public OperationResult PassPercentage()
        {
            if (_students.Count == 0)
                return OperationResult.Ok(message: "No hay estudiantes en el grupo.", data: 0.0);

            int passed = _students.Count(s => s.ComputeFinal() >= 70);
            double pct = (passed * 100.0) / _students.Count;
            return OperationResult.Ok(data: pct, message: $"Aprobados: {passed}/{_students.Count} = {pct:0.##}%");
        }
    }

    // Docente con múltiples grupos (cada grupo pertenece a una asignatura)
    public class Teacher : Person
    {
        private readonly List<Group> _groups = new();
        public IReadOnlyList<Group> Groups => _groups;

        public OperationResult AddGroup(Group g)
        {
            if (g == null) return OperationResult.Fail("Grupo nulo.");
            if (_groups.Any(x => x.Id.Equals(g.Id, StringComparison.OrdinalIgnoreCase)))
                return OperationResult.Fail($"Ya existe un grupo con ID {g.Id}.");
            _groups.Add(g);
            return OperationResult.Ok(message: "Grupo agregado.");
        }

        public Group? FindGroupById(string id)
            => _groups.FirstOrDefault(g => g.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

        public OperationResult ListGroups()
        {
            var lines = new List<string>();
            lines.Add($"Docente: {Name} (ID {Id})");
            lines.Add(new string('-', 50));
            if (_groups.Count == 0) { lines.Add("No tiene grupos registrados."); }
            else
            {
                foreach (var g in _groups)
                    lines.Add($"[{g.Id}] {g.CourseName} - {g.Name}  | Estudiantes: {g.Students.Count}");
            }
            return OperationResult.Ok(data: lines);
        }
    }

    // 3) APLICACIÓN DE CONSOLA (entrada por teclado + menús)
   
    public static class Program
    {
        private static Teacher _teacher = new Teacher
        {
            Id = "D001",
            Name = "Docente Demo"
        };

        public static void Main()
        {
            // Crea grupos de ejemplo para acelerar pruebas 
            SeedSampleData();

            while (true)
            {
                Console.Clear();
                PrintHeader("Control de Estudiantes - Universidad");
                Console.WriteLine("1) Listar grupos del docente");
                Console.WriteLine("2) Crear grupo");
                Console.WriteLine("3) Agregar estudiante a un grupo");
                Console.WriteLine("4) Registrar calificación (examen/práctica)");
                Console.WriteLine("5) Mostrar calificaciones por grupo");
                Console.WriteLine("6) Calcular % aprobados por grupo");
                Console.WriteLine("0) Salir");
                Console.Write("\nElige una opción: ");
                var opt = Console.ReadLine()?.Trim();

                try
                {
                    switch (opt)
                    {
                        case "1": DoListGroups(); break;
                        case "2": DoCreateGroup(); break;
                        case "3": DoAddStudent(); break;
                        case "4": DoRegisterGrade(); break;
                        case "5": DoShowGroupGrades(); break;
                        case "6": DoPassPercentage(); break;
                        case "0": return;
                        default:
                            Pause("Opción no válida.");
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Pause($"Error inesperado: {ex.Message}");
                }
            }
        }

        // ----------------------- Menú: Operaciones -----------------------

        private static void DoListGroups()
        {
            var res = _teacher.ListGroups();
            PrintResultLines(res);
            Pause();
        }

        private static void DoCreateGroup()
        {
            Console.Write("ID del grupo (ej.G1): ");
            string id = (Console.ReadLine() ?? "").Trim();

            Console.Write("Nombre del grupo (ej. Grupo A): ");
            string name = (Console.ReadLine() ?? "").Trim();

            Console.Write("Nombre de la asignatura (ej. Programacion I): ");
            string course = (Console.ReadLine() ?? "").Trim();

            var res = _teacher.AddGroup(new Group
            {
                Id = id,
                Name = name,
                CourseName = course
            });

            PrintOneLine(res);
            Pause();
        }

        private static void DoAddStudent()
        {
            var grp = PromptGroup();
            if (grp == null) return;

            Console.Write("Matricula del estudiante: ");
            string id = (Console.ReadLine() ?? "").Trim();

            Console.Write("Nombre del estudiante: ");
            string name = (Console.ReadLine() ?? "").Trim();

            Console.Write("Modalidad (1=Presencial, 2=Virtual): ");
            var modStr = (Console.ReadLine() ?? "").Trim();
            if (!int.TryParse(modStr, out int modVal) || (modVal != 1 && modVal != 2))
            {
                Pause("Modalidad inválida.");
                return;
            }

            Student s = (modVal == 1) ? new InPersonStudent() : new DistanceStudent();
            s.Id = id;
            s.Name = name;

            var res = grp.AddStudent(s);
            PrintOneLine(res);
            Pause();
        }

        private static void DoRegisterGrade()
        {
            var grp = PromptGroup();
            if (grp == null) return;

            Console.Write("Matricula del estudiante: ");
            string id = (Console.ReadLine() ?? "").Trim();

            Console.Write("Tipo (1=Examen, 2=Practica): ");
            var typeStr = (Console.ReadLine() ?? "").Trim();
            if (!int.TryParse(typeStr, out int typeVal) || (typeVal != 1 && typeVal != 2))
            {
                Pause("Tipo inválido.");
                return;
            }

            Console.Write("Calificación (0..100): ");
            var scoreStr = (Console.ReadLine() ?? "").Trim();
            if (!double.TryParse(scoreStr, out double score))
            {
                Pause("Calificación inválida.");
                return;
            }

            var res = grp.RegisterGrade(id, (GradeType)typeVal, score);
            PrintOneLine(res);
            Pause();
        }

        private static void DoShowGroupGrades()
        {
            var grp = PromptGroup();
            if (grp == null) return;

            var res = grp.ListGrades();
            PrintResultLines(res);
            Pause();
        }

        private static void DoPassPercentage()
        {
            var grp = PromptGroup();
            if (grp == null) return;

            var res = grp.PassPercentage();
            PrintOneLine(res); 
            if (res.data is double pct)
                Console.WriteLine($"Porcentaje numérico: {pct:0.##}%");
            Pause();
        }


        private static Group? PromptGroup()
        {
            Console.WriteLine("Grupos disponibles:");
            var listRes = _teacher.ListGroups();
            PrintResultLines(listRes);

            Console.Write("\nIngresa el ID del grupo: ");
            string id = (Console.ReadLine() ?? "").Trim();
            var grp = _teacher.FindGroupById(id);
            if (grp == null)
            {
                Pause("Grupo no encontrado.");
                return null;
            }
            return grp;
        }

        private static void PrintHeader(string title)
        {
            Console.WriteLine(new string('=', title.Length));
            Console.WriteLine(title);
            Console.WriteLine(new string('=', title.Length));
            Console.WriteLine();
        }

        private static void PrintOneLine(OperationResult res)
        {
            if (res.success) Console.ForegroundColor = ConsoleColor.Green;
            else Console.ForegroundColor = ConsoleColor.Red;

            Console.WriteLine(res.message);
            Console.ResetColor();
        }

        private static void PrintResultLines(OperationResult res)
        {
            PrintOneLine(res);
            if (res.data is IEnumerable<string> lines)
            {
                foreach (var line in lines) Console.WriteLine(line);
            }
            else if (res.data != null && res.data is not string)
            {
                Console.WriteLine(res.data);
            }
        }

        private static void Pause(string msg = "Presiona ENTER para continuar...")
        {
            Console.WriteLine();
            Console.Write(msg);
            Console.ReadLine();
        }

        // Datos de ejemplo 
        private static void SeedSampleData()
        {
            var g1 = new Group { Id = "G1", Name = "Grupo A", CourseName = "Programación I" };
            var g2 = new Group { Id = "G2", Name = "Grupo B", CourseName = "Estructuras de Datos" };
            _teacher.AddGroup(g1);
            _teacher.AddGroup(g2);

            var s1 = new InPersonStudent { Id = "2024001", Name = "Ana Pérez" };
            var s2 = new DistanceStudent { Id = "2024002", Name = "Luis Gómez" };
            var s3 = new InPersonStudent { Id = "2024003", Name = "María Lara" };

            g1.AddStudent(s1);
            g1.AddStudent(s2);
            g1.AddStudent(s3);

            g1.RegisterGrade("2024001", GradeType.Exam, 85);
            g1.RegisterGrade("2024001", GradeType.Practice, 90);

            g1.RegisterGrade("2024002", GradeType.Exam, 60);
            g1.RegisterGrade("2024002", GradeType.Practice, 75);

            g1.RegisterGrade("2024003", GradeType.Exam, 70);
            g1.RegisterGrade("2024003", GradeType.Practice, 65);
        }
    }
}
