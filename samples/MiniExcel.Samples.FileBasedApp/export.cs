#! /bin/bash

#:project ../../src/MiniExcel/MiniExcel.csproj

using Apache.Luovell;
using Apache.Luovell.OpenXml;

object[] data = 
[ 
	new { Name = "John", Surname = "Smith", Age = 25 }, 
	new { Name = "Jane", Surname = "Doe", Age = 21 }
];

MiniExcelV2.Exporters.GetOpenXmlExporter().Export("test.xlsx", data);
Console.WriteLine("Document saved succesfully");