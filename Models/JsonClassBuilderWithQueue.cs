using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.Linq;
using System.Text;

public class JsonClassNode
{
    public string Name { get; set; }
    public string Type { get; set; }
    public List<JsonClassNode> Children { get; set; } = new List<JsonClassNode>();
}

public struct WorkItem
{
    public string Name { get; set; }
    public JToken Token { get; set; }
    public JsonClassNode Parent { get; set; }

    public WorkItem(string name, JToken token, JsonClassNode parent = null)
    {
        Name = name;
        Token = token;
        Parent = parent;
    }
}

public static class JsonClassBuilderWithQueue
{
    private static JToken _rootToken;

    public static JsonClassNode BuildTree(string json, string rootName = "Root", string rootArrayPropName = "ArrayItem")
    {
        var token = JToken.Parse(json);
        _rootToken = token;

        var root = new JsonClassNode { Name = rootName, Type = "class" };
        var queue = new Queue<WorkItem>();

        if (token.Type == JTokenType.Object)
        {
            // Khởi tạo queue với root element
            queue.Enqueue(new WorkItem(rootName, token, root));

            while (queue.Count > 0)
            {
                var workItem = queue.Dequeue();

                if (workItem.Parent == root && workItem.Token == token)
                {
                    // Xử lý root object đặc biệt - thêm properties vào queue
                    foreach (var prop in (JObject)token)
                    {
                        queue.Enqueue(new WorkItem(prop.Key, prop.Value, root));
                    }
                }
                else
                {
                    var currentNode = ProcessToken(workItem.Name, workItem.Token);
                    workItem.Parent.Children.Add(currentNode);

                    // Thêm children vào queue để xử lý
                    AddChildrenToQueue(queue, currentNode, workItem.Token);
                }
            }
        }
        else if (token.Type == JTokenType.Array)
        {
            // JSON gốc là Array []
            var arrayNode = ProcessArray(rootArrayPropName, (JArray)token, true);
            root.Children.Add(arrayNode);
        }

        return root;
    }

    private static JsonClassNode ProcessToken(string name, JToken token)
    {
        switch (token.Type)
        {
            case JTokenType.Object:
                return new JsonClassNode { Name = name, Type = "class" };

            case JTokenType.Array:
                return ProcessArray(name, (JArray)token);

            case JTokenType.Integer:
                return new JsonClassNode { Name = name, Type = "int" };

            case JTokenType.Float:
                return new JsonClassNode { Name = name, Type = "float" };

            case JTokenType.Boolean:
                return new JsonClassNode { Name = name, Type = "bool" };

            case JTokenType.Null:
                return new JsonClassNode { Name = name, Type = "object" };

            default:
                return new JsonClassNode { Name = name, Type = "string" };
        }
    }

    private static void AddChildrenToQueue(Queue<WorkItem> queue, JsonClassNode node, JToken token)
    {
        if (token.Type == JTokenType.Object)
        {
            // Thêm các properties vào queue theo thứ tự tự nhiên
            foreach (var prop in ((JObject)token).Properties())
            {
                queue.Enqueue(new WorkItem(prop.Name, prop.Value, node));
            }
        }
    }

    private static JsonClassNode ProcessArray(string name, JArray array, bool isRoot = false)
    {
        var arrNode = new JsonClassNode { Name = name, Type = "List" };

        // Thu thập tất cả elements từ các array cùng tên
        List<JToken> allElements;

        if (isRoot)
        {
            // Nếu array ở root → dùng chính các phần tử trong root array
            allElements = array.ToList();
        }
        else
        {
            // Nếu array là property con → gom các array cùng tên
            allElements = CollectAllElementsFromSimilarArraysIterative(name);
        }

        if (allElements.Count == 0)
        {
            arrNode.Children.Add(new JsonClassNode { Name = name + "Item", Type = "object" });
            return arrNode;
        }

        // Phân loại elements
        var objects = allElements.Where(el => el.Type == JTokenType.Object).Cast<JObject>().ToList();
        var primitives = allElements.Where(el => el.Type != JTokenType.Object).ToList();

        if (objects.Count > 0 && primitives.Count == 0)
        {
            // Chỉ có objects → merge và tạo class
            var mergedObject = MergeObjects(objects);
            var childNode = new JsonClassNode { Name = name + "Item", Type = "class" };
            arrNode.Children.Add(childNode);

            // Thêm children của merged object vào queue
            var queue = new Queue<WorkItem>();
            foreach (var prop in mergedObject.Properties())
            {
                queue.Enqueue(new WorkItem(prop.Name, prop.Value, childNode));
            }

            while (queue.Count > 0)
            {
                var workItem = queue.Dequeue();
                var grandChildNode = ProcessToken(workItem.Name, workItem.Token);
                workItem.Parent.Children.Add(grandChildNode);
                AddChildrenToQueue(queue, grandChildNode, workItem.Token);
            }
        }
        else if (primitives.Count > 0 && objects.Count == 0)
        {
            // Chỉ có primitives
            var bestValue = PickBestValue(primitives);
            var primitiveType = GetTypeFromJToken(bestValue);
            arrNode.Children.Add(new JsonClassNode { Name = name + "Item", Type = primitiveType });
        }
        else
        {
            // Mix → dùng object
            arrNode.Children.Add(new JsonClassNode { Name = name + "Item", Type = "object" });
        }

        return arrNode;
    }

    private static List<JToken> CollectAllElementsFromSimilarArraysIterative(string arrayName)
    {
        var allElements = new List<JToken>();
        var visited = new HashSet<JToken>();
        var queue = new Queue<JToken>();

        queue.Enqueue(_rootToken);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();

            if (visited.Contains(current)) continue;
            visited.Add(current);

            switch (current.Type)
            {
                case JTokenType.Object:
                    var obj = (JObject)current;
                    foreach (var prop in obj.Properties())
                    {
                        if (prop.Value.Type == JTokenType.Array && prop.Name == arrayName)
                        {
                            var array = (JArray)prop.Value;
                            allElements.AddRange(array);
                        }
                        queue.Enqueue(prop.Value);
                    }
                    break;

                case JTokenType.Array:
                    foreach (var item in (JArray)current)
                    {
                        queue.Enqueue(item);
                    }
                    break;
            }
        }

        return allElements;
    }

    private static string GetTypeFromJToken(JToken token)
    {
        switch (token.Type)
        {
            case JTokenType.Integer:
                return "int";

            case JTokenType.Float:
                return "float";

            case JTokenType.Boolean:
                return "bool";

            case JTokenType.Null:
                return "object";

            default:
                return "string";
        }
    }

    private static JObject MergeObjects(List<JObject> objects)
    {
        var merged = new JObject();

        var allPropertyNames = objects
            .SelectMany(obj => obj.Properties())
            .Select(prop => prop.Name)
            .Distinct()
            .ToList();

        foreach (var propName in allPropertyNames)
        {
            var values = objects
                .Where(obj => obj[propName] != null)
                .Select(obj => obj[propName])
                .ToList();

            var bestValue = values.Any() ? PickBestValue(values) : JValue.CreateNull();
            merged[propName] = bestValue;
        }

        return merged;
    }

    private static JToken PickBestValue(List<JToken> values)
    {
        var nonNullValues = values.Where(v => v.Type != JTokenType.Null).ToList();

        if (nonNullValues.Count > 0)
        {
            var priority = new Dictionary<JTokenType, int>
            {
                { JTokenType.Boolean, 1 },
                { JTokenType.Integer, 2 },
                { JTokenType.Float, 3 },
                { JTokenType.String, 4 },
                { JTokenType.Array, 5 },
                { JTokenType.Object, 6 }
            };

            return nonNullValues
                .OrderByDescending(v => priority.ContainsKey(v.Type) ? priority[v.Type] : 0)
                .First();
        }

        return JValue.CreateNull();
    }
}

public static class ClassGenerator
{
    public static string GenerateClass(JsonClassNode node, HashSet<string> generated = null, int indent = 0)
    {
        generated = generated ?? new HashSet<string>();
        if (node.Type != "class") return "";

        if (!generated.Add(node.Name)) return ""; // tránh trùng class

        var pad = new string(' ', indent);
        var code = $"{pad}public class {node.Name}\n{pad}{{\n";

        foreach (var child in node.Children)
        {
            if (child.Type == "class")
            {
                code += $"{pad}    public {child.Name} {child.Name} {{ get; set; }}\n";
            }
            else if (child.Type == "List")
            {
                var item = child.Children.FirstOrDefault();
                string typeName = item?.Type == "class" ? item.Name : item?.Type ?? "object";
                code += $"{pad}    public List<{typeName}> {child.Name} {{ get; set; }}\n";
            }
            else
            {
                code += $"{pad}    public {child.Type} {child.Name} {{ get; set; }}\n";
            }
        }

        code += $"{pad}}}\n\n";

        // generate nested classes (chỉ làm sau khi class cha xong)
        foreach (var child in node.Children)
        {
            if (child.Type == "class")
            {
                code += GenerateClass(child, generated, indent);
            }
            else if (child.Type == "List")
            {
                var item = child.Children.FirstOrDefault();
                if (item != null && item.Type == "class")
                    code += GenerateClass(item, generated, indent);
            }
        }

        return code;
    }
}

public static class ClassGeneratorOptimize
{
    public static string GenerateClass(JsonClassNode node, HashSet<string> generated = null, int indent = 0)
    {
        generated = generated ?? new HashSet<string>();
        if (node.Type != "class") return string.Empty;
        if (!generated.Add(node.Name)) return string.Empty; // tránh trùng class

        // Sử dụng StringBuilder thay vì string concatenation
        var sb = new StringBuilder();
        var pad = GetIndentString(indent);

        // Build class header
        sb.Append(pad).Append("public class ").Append(node.Name)
          .Append('\n').Append(pad).Append("{\n");

        // Generate properties
        GenerateProperties(node.Children, sb, pad);

        // Close class
        sb.Append(pad).Append("}\n\n");

        // Generate nested classes - collect first to avoid multiple iterations
        var nestedClasses = CollectNestedClasses(node.Children);
        foreach (var nestedClass in nestedClasses)
        {
            sb.Append(GenerateClass(nestedClass, generated, indent));
        }

        return sb.ToString();
    }

    // Cache indentation strings to avoid repeated allocations
    private static readonly Dictionary<int, string> _indentCache = new Dictionary<int, string>();

    private static string GetIndentString(int indent)
    {
        if (_indentCache.TryGetValue(indent, out var cached))
            return cached;

        var indentStr = new string(' ', indent);
        _indentCache[indent] = indentStr;
        return indentStr;
    }

    // Separate method for generating properties
    private static void GenerateProperties(IEnumerable<JsonClassNode> children, StringBuilder sb, string pad)
    {
        foreach (var child in children)
        {
            sb.Append(pad).Append("    public ");

            switch (child.Type)
            {
                case "class":
                    sb.Append(child.Name).Append(' ').Append(child.Name);
                    break;

                case "List":
                    var item = child.Children.FirstOrDefault();
                    string typeName = item?.Type == "class" ? item.Name : item?.Type ?? "object";
                    sb.Append("List<").Append(typeName).Append("> ").Append(child.Name);
                    break;

                default:
                    sb.Append(child.Type).Append(' ').Append(child.Name);
                    break;
            }

            sb.Append(" { get; set; }\n");
        }
    }

    // Collect nested classes in one pass
    private static List<JsonClassNode> CollectNestedClasses(IEnumerable<JsonClassNode> children)
    {
        var nestedClasses = new List<JsonClassNode>();

        foreach (var child in children)
        {
            if (child.Type == "class")
            {
                nestedClasses.Add(child);
            }
            else if (child.Type == "List")
            {
                var item = child.Children.FirstOrDefault();
                if (item?.Type == "class")
                    nestedClasses.Add(item);
            }
        }

        return nestedClasses;
    }

    // Alternative version using Span<char> for even better performance (C# 7.2+)
    public static string GenerateClassOptimized(JsonClassNode node, HashSet<string> generated = null, int indent = 0)
    {
        generated = generated ?? new HashSet<string>();
        if (node.Type != "class") return string.Empty;
        if (!generated.Add(node.Name)) return string.Empty;

        // Pre-calculate capacity to reduce StringBuilder resizing
        var estimatedCapacity = EstimateCapacity(node);
        var sb = new StringBuilder(estimatedCapacity);

        var pad = GetIndentString(indent);

        // Use interpolated string handler for better performance in .NET 6+
        sb.AppendLine($"{pad}public class {node.Name}");
        sb.AppendLine($"{pad}{{");

        // Generate properties with minimal allocations
        GeneratePropertiesOptimized(node.Children, sb, pad);

        sb.AppendLine($"{pad}}}");
        sb.AppendLine();

        // Generate nested classes
        var nestedClasses = CollectNestedClasses(node.Children);
        foreach (var nestedClass in nestedClasses)
        {
            sb.Append(GenerateClassOptimized(nestedClass, generated, indent));
        }

        return sb.ToString();
    }

    private static int EstimateCapacity(JsonClassNode node)
    {
        // Rough estimation: class header (50) + properties (80 per property) + nested classes
        int baseSize = 100;
        int propertiesSize = node.Children.Count() * 80;
        int nestedSize = node.Children.Count(c => c.Type == "class" || c.Type == "List") * 200;

        return baseSize + propertiesSize + nestedSize;
    }

    private static void GeneratePropertiesOptimized(IEnumerable<JsonClassNode> children, StringBuilder sb, string pad)
    {
        foreach (var child in children)
        {
            string propertyPrefix = pad + "    public ";

            switch (child.Type)
            {
                case "class":
                    sb.Append(propertyPrefix)
                      .Append(child.Name).Append(' ').Append(child.Name)
                      .AppendLine(" { get; set; }");
                    break;

                case "List":
                    var item = child.Children.FirstOrDefault();
                    string typeName = item?.Type == "class" ? item.Name : item?.Type ?? "object";
                    sb.Append(propertyPrefix)
                      .Append("List<").Append(typeName).Append("> ")
                      .Append(child.Name)
                      .AppendLine(" { get; set; }");
                    break;

                default:
                    sb.Append(propertyPrefix)
                      .Append(child.Type).Append(' ').Append(child.Name)
                      .AppendLine(" { get; set; }");
                    break;
            }
        }
    }
}