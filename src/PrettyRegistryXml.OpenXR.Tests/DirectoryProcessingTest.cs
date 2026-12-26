// Copyright 2026 Google LLC
//
// SPDX-License-Identifier: MIT

#nullable enable

using System;
using System.IO;
using System.Xml;
using PrettyRegistryXml.Core;
using Xunit;

namespace PrettyRegistryXml.OpenXR.Tests
{
    public sealed class DirectoryProcessingTest : IDisposable
    {
        private readonly string _tempRoot;

        public DirectoryProcessingTest()
        {
            _tempRoot = Path.Combine(Path.GetTempPath(), "PrettyRegistryXmlTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempRoot);
        }

        public void Dispose()
        {
            if (Directory.Exists(_tempRoot))
            {
                Directory.Delete(_tempRoot, recursive: true);
            }
        }

        private static string ReadTestFile(string filename)
            => File.ReadAllText(Path.Join(TestDataUtils.GetTestFileDir(), filename));

        private static string ReadNormalized(string path)
            => TestDataUtils.NormalizeText(File.ReadAllText(path));

        private string CreateSubDir(string relativePath)
        {
            var dir = Path.Combine(_tempRoot, relativePath);
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static void WriteFile(string root, string relativePath, string content)
        {
            var fullPath = Path.Combine(root, relativePath);
            var parent = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }
            File.WriteAllText(fullPath, content);
        }

        [Fact]
        public void ProcessesDirectoryRecursivelyToOutputDirectory()
        {
            var inputDir = CreateSubDir("input");
            var outputDir = Path.Combine(_tempRoot, "output");

            var inputXml = ReadTestFile("align-members-in.xml");
            var expectedXml = TestDataUtils.NormalizeText(ReadTestFile("align-members-out.xml"));
            var sampleXml = ReadTestFile("sample.xml");
            var expectedSampleXml = TestDataUtils.NormalizeText(sampleXml);

            WriteFile(inputDir, "root.xml", inputXml);
            WriteFile(inputDir, Path.Combine("sub", "nested.xml"), inputXml);
            WriteFile(inputDir, Path.Combine("sub", "deep", "UPPER.XML"), sampleXml);
            WriteFile(inputDir, "README.txt", "not xml");
            WriteFile(inputDir, Path.Combine("sub", "schema.rnc"), "not xml");

            var formatter = new XmlFormatter(new Options
            {
                SortCodes = false,
                DeindentExtensions = true,
                AlignMemberNames = true,
            });

            int count = RegistryProcessor.ProcessDirectory(formatter, inputDir, outputDir);
            Assert.Equal(3, count);

            // Output tree is recreated with formatted files of the same names.
            Assert.Equal(expectedXml, ReadNormalized(Path.Combine(outputDir, "root.xml")));
            Assert.Equal(expectedXml, ReadNormalized(Path.Combine(outputDir, "sub", "nested.xml")));
            Assert.Equal(expectedSampleXml, ReadNormalized(Path.Combine(outputDir, "sub", "deep", "UPPER.XML")));

            // Non-XML files are skipped.
            Assert.False(File.Exists(Path.Combine(outputDir, "README.txt")));
            Assert.False(File.Exists(Path.Combine(outputDir, "sub", "schema.rnc")));

            // Original input files remain untouched.
            Assert.Equal(TestDataUtils.NormalizeText(inputXml), ReadNormalized(Path.Combine(inputDir, "root.xml")));
            Assert.Equal(TestDataUtils.NormalizeText(inputXml), ReadNormalized(Path.Combine(inputDir, "sub", "nested.xml")));
        }

        [Fact]
        public void ReplacesFilesInPlaceWhenOutputEqualsInput()
        {
            var dir = CreateSubDir("inplace");
            var inputXml = ReadTestFile("align-members-in.xml");
            var expectedXml = TestDataUtils.NormalizeText(ReadTestFile("align-members-out.xml"));

            WriteFile(dir, "top.xml", inputXml);
            WriteFile(dir, Path.Combine("a", "b", "leaf.xml"), inputXml);
            WriteFile(dir, "keep.txt", "untouched");

            var formatter = new XmlFormatter(new Options
            {
                SortCodes = false,
                DeindentExtensions = true,
                AlignMemberNames = true,
            });

            // Use trailing separator / relative segment to verify normalized path equality.
            string equivalentOutputDir = Path.Combine(dir, ".") + Path.DirectorySeparatorChar;
            int count = RegistryProcessor.ProcessDirectory(formatter, dir, equivalentOutputDir);
            Assert.Equal(2, count);

            Assert.Equal(expectedXml, ReadNormalized(Path.Combine(dir, "top.xml")));
            Assert.Equal(expectedXml, ReadNormalized(Path.Combine(dir, "a", "b", "leaf.xml")));
            Assert.Equal("untouched", File.ReadAllText(Path.Combine(dir, "keep.txt")));
        }

        [Fact]
        public void OutputSubdirectoryInsideInputDirectoryIsSkipped()
        {
            var inputDir = CreateSubDir("nested-out-input");
            var outputDir = Path.Combine(inputDir, "out");
            var inputXml = ReadTestFile("align-members-in.xml");
            var expectedXml = TestDataUtils.NormalizeText(ReadTestFile("align-members-out.xml"));

            WriteFile(inputDir, "a.xml", inputXml);
            WriteFile(inputDir, Path.Combine("sub", "b.xml"), inputXml);

            var formatter = new XmlFormatter(new Options { SortCodes = false });

            // Run twice to ensure existing files inside outputDir are not re-processed into outputDir/out.
            Assert.Equal(2, RegistryProcessor.ProcessDirectory(formatter, inputDir, outputDir));
            Assert.Equal(2, RegistryProcessor.ProcessDirectory(formatter, inputDir, outputDir));

            Assert.Equal(expectedXml, ReadNormalized(Path.Combine(outputDir, "a.xml")));
            Assert.Equal(expectedXml, ReadNormalized(Path.Combine(outputDir, "sub", "b.xml")));
            Assert.False(Directory.Exists(Path.Combine(outputDir, "out")));
        }

        [Fact]
        public void EmptyDirectoryCreatesOutputDirectoryAndReturnsZero()
        {
            var inputDir = CreateSubDir("empty-in");
            var outputDir = Path.Combine(_tempRoot, "empty-out");
            var formatter = new XmlFormatter(new Options());

            int count = RegistryProcessor.ProcessDirectory(formatter, inputDir, outputDir);

            Assert.Equal(0, count);
            Assert.True(Directory.Exists(outputDir));
        }

        [Fact]
        public void ThrowsWhenInputIsDirectoryAndOutputIsExistingFile()
        {
            var inputDir = CreateSubDir("err-dir-in");
            var existingFile = Path.Combine(_tempRoot, "existing.xml");
            File.WriteAllText(existingFile, "<registry/>");
            var formatter = new XmlFormatter(new Options());

            Assert.Throws<ArgumentException>(() => RegistryProcessor.ProcessDirectory(formatter, inputDir, existingFile));
        }

        [Fact]
        public void ThrowsWhenInputIsFileAndOutputIsExistingDirectory()
        {
            var existingDir = CreateSubDir("err-dir-out");
            var inputFile = Path.Combine(_tempRoot, "input.xml");
            File.WriteAllText(inputFile, ReadTestFile("sample.xml"));
            var formatter = new XmlFormatter(new Options());

            Assert.Throws<ArgumentException>(() => RegistryProcessor.ProcessFile(formatter, inputFile, existingDir));
        }

        [Fact]
        public void ThrowsFileNotFoundWhenInputDoesNotExist()
        {
            var missing = Path.Combine(_tempRoot, "does-not-exist");
            var formatter = new XmlFormatter(new Options());

            Assert.Throws<FileNotFoundException>(() => RegistryProcessor.ProcessPath(formatter, missing));
        }

        [Fact]
        public void ReportsFailingFilenameOnMalformedXmlInDirectory()
        {
            var inputDir = CreateSubDir("bad-xml-in");
            var outputDir = Path.Combine(_tempRoot, "bad-xml-out");
            WriteFile(inputDir, "good.xml", ReadTestFile("sample.xml"));
            WriteFile(inputDir, Path.Combine("sub", "broken.xml"), "<registry><unclosed></registry>");

            var formatter = new XmlFormatter(new Options());

            var ex = Assert.Throws<InvalidOperationException>(() => RegistryProcessor.ProcessDirectory(formatter, inputDir, outputDir));
            Assert.Contains("broken.xml", ex.Message);
            Assert.IsType<XmlException>(ex.InnerException);
        }

        [Fact]
        public void ProcessPathDispatchesBothFilesAndDirectories()
        {
            var formatter = new XmlFormatter(new Options { SortCodes = false });
            var inputXml = ReadTestFile("align-members-in.xml");
            var expectedXml = TestDataUtils.NormalizeText(ReadTestFile("align-members-out.xml"));

            // Single file via ProcessPath (in-place when output omitted)
            var singleFile = Path.Combine(_tempRoot, "single.xml");
            File.WriteAllText(singleFile, inputXml);
            Assert.Equal(1, RegistryProcessor.ProcessPath(formatter, singleFile));
            Assert.Equal(expectedXml, ReadNormalized(singleFile));

            // Directory via ProcessPath
            var dir = CreateSubDir("dispatch-dir");
            var outDir = Path.Combine(_tempRoot, "dispatch-out");
            WriteFile(dir, "a.xml", inputXml);
            WriteFile(dir, Path.Combine("sub", "b.xml"), inputXml);
            Assert.Equal(2, RegistryProcessor.ProcessPath(formatter, dir, outDir));
            Assert.Equal(expectedXml, ReadNormalized(Path.Combine(outDir, "a.xml")));
            Assert.Equal(expectedXml, ReadNormalized(Path.Combine(outDir, "sub", "b.xml")));
        }
    }
}
