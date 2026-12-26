// Copyright 2021-2023 Collabora, Ltd
//
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using System.Xml;

using PrettyRegistryXml.Core;

namespace PrettyRegistryXml.OpenXR
{
    /// <summary>
    /// The main entry point class for the OpenXR registry formatter
    /// </summary>
    public class Program
    {

        /// <summary>
        /// The inner method used to do the formatting once we have the options parsed.
        /// </summary>
        /// <param name="options"></param>
        public static void Run(Options options)
        {
            Console.WriteLine("Configuration:");
            Console.WriteLine(options.ToString());

            var formatter = new XmlFormatter(options);
            if (Directory.Exists(options.InputFile))
            {
                Console.WriteLine($"Processing XML files recursively from {options.InputFile} to {options.ActualOutputFile}");
                int count = RegistryProcessor.ProcessDirectory(
                    formatter,
                    options.InputFile,
                    options.ActualOutputFile,
                    (inputFile, outputFile) => Console.WriteLine($"Formatted {inputFile} -> {outputFile}"));
                Console.WriteLine($"Processed {count} XML file(s)");
            }
            else
            {
                Console.WriteLine($"Formatting registry {options.InputFile} -> {options.ActualOutputFile}");
                RegistryProcessor.ProcessFile(formatter, options.InputFile, options.ActualOutputFile);
            }
        }

        static int Main(string[] args)
        {
            var options = Options.Parse(args);
            if (string.IsNullOrEmpty(options.InputFile))
            {
                Console.WriteLine("Usage: PrettyRegistryXml.OpenXR <input> [<output>] [--wrap-extensions=true/false] ...");
                Console.WriteLine("  <input>  Path to an XML file, or a directory to process *.xml files recursively.");
                Console.WriteLine("  <output> Output file or directory path (defaults to <input>, replacing in-place).");
                return 0;
            }

            try
            {
                Run(options);
                return 0;
            }
            catch (AggregateException ex)
            {
                foreach (var inner in ex.Flatten().InnerExceptions)
                {
                    Console.Error.WriteLine($"Error: {inner.Message}");
                }
                return 1;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is XmlException || ex is InvalidOperationException)
            {
                Console.Error.WriteLine($"Error: {ex.Message}");
                return 1;
            }
        }
    }
}
