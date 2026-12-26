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
            Console.WriteLine($"Formatting registry {options.InputFile} -> {options.ActualOutputFile}");
            RegistryProcessor.ProcessFile(formatter, options.InputFile, options.ActualOutputFile);
        }

        static int Main(string[] args)
        {
            var options = Options.Parse(args);
            if (string.IsNullOrEmpty(options.InputFile))
            {
                Console.WriteLine("Usage: PrettyRegistryXml.OpenXR <input> [<output>] [--wrap-extensions=true/false] ...");
                return 0;
            }

            try
            {
                Run(options);
                return 0;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is XmlException || ex is InvalidOperationException)
            {
                Console.Error.WriteLine($"Error: {ex.Message}");
                return 1;
            }
        }
    }
}
