// Copyright 2026 Google LLC
//
// SPDX-License-Identifier: MIT

#nullable enable

using System;
using System.IO;
using System.Xml.Linq;

namespace PrettyRegistryXml.Core
{
    /// <summary>
    /// Utilities for formatting registry XML files.
    /// </summary>
    public static class RegistryProcessor
    {
        /// <summary>
        /// Format a single XML file and write the result to <paramref name="outputFile"/>.
        /// </summary>
        /// <remarks>
        /// When <paramref name="outputFile"/> resolves to the same file as <paramref name="inputFile"/>,
        /// the file is replaced in-place after parsing and formatting succeed.
        /// </remarks>
        /// <param name="formatter">The formatter policy to apply.</param>
        /// <param name="inputFile">Path to the input XML file.</param>
        /// <param name="outputFile">Path to write the formatted XML file.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="formatter"/> is null.</exception>
        /// <exception cref="ArgumentException">Thrown when <paramref name="inputFile"/> or <paramref name="outputFile"/> is empty, or when <paramref name="outputFile"/> is an existing directory.</exception>
        /// <exception cref="FileNotFoundException">Thrown when <paramref name="inputFile"/> does not exist.</exception>
        public static void ProcessFile(XmlFormatterBase formatter, string inputFile, string outputFile)
        {
            ArgumentNullException.ThrowIfNull(formatter, nameof(formatter));
            if (string.IsNullOrEmpty(inputFile))
            {
                throw new ArgumentException("Input file path must not be null or empty.", nameof(inputFile));
            }
            if (string.IsNullOrEmpty(outputFile))
            {
                throw new ArgumentException("Output file path must not be null or empty.", nameof(outputFile));
            }
            if (!File.Exists(inputFile))
            {
                throw new FileNotFoundException($"Input file not found: {inputFile}", inputFile);
            }
            if (Directory.Exists(outputFile))
            {
                throw new ArgumentException(
                    $"Output path '{outputFile}' is an existing directory, but input path '{inputFile}' is a file.",
                    nameof(outputFile));
            }

            var roundtripper = XmlRoundtripper.ParseAndLoad(inputFile, out XDocument document);
            var result = formatter.Process(document);

            string? parentDir = Path.GetDirectoryName(outputFile);
            if (!string.IsNullOrEmpty(parentDir))
            {
                Directory.CreateDirectory(parentDir);
            }

            using var outStream = new FileStream(outputFile, FileMode.Create, FileAccess.Write);
            roundtripper.Write(result, outStream);
        }
    }
}
