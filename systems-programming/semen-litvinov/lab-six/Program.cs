using System;
using System.IO;
using System.Windows.Forms;

namespace ClipboardDemo
{
    internal class Program
    {
        [STAThread]
        static void Main()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            // Вывести текст из буфера
            if (Clipboard.ContainsText())
                Console.WriteLine("Из буфера: " + Clipboard.GetText());
            else
                Console.WriteLine("Формат данных не поддерживается");

            // Скопировать текст в буфер
            Clipboard.SetText("Hello world!");
            Console.WriteLine("Скопировано в буфер: Hello world!");

            // Вставить текст из буфера
            File.WriteAllText("clipboard_output.txt", Clipboard.GetText());
            Console.WriteLine("Текст вставлен в файл clipboard_output.txt");

            Console.WriteLine("Нажмите любую клавишу для выхода...");  
            Console.ReadKey();
        }
    }
}