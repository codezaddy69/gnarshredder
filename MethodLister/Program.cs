using System;
using System.Reflection;
using System.Linq;
using OpenAI;

class Program
{
    static void Main()
    {
        var client = new OpenAIClient(new System.ClientModel.ApiKeyCredential("sk-fake"));
        var type = client.GetType();
        Console.WriteLine("--- OpenAIModel properties ---");
        foreach (var prop in typeof(OpenAI.Models.OpenAIModel).GetProperties())
        {
            Console.WriteLine($"Prop: {prop.Name} ({prop.PropertyType.Name})");
        }
    }
}
