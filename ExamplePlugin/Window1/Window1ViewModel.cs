using Caliburn.Micro;
using Microsoft.Win32;
using RoboticsShared;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel.Composition;
using System.ComponentModel.Composition.Primitives;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;
using VisualComponents.Create3D;
using VisualComponents.UX.Shared;

namespace ExamplePlugin.Window1
{
    internal class Window1ViewModel : DockableScreen
    {
        private SnapAction _Snap = null;
        private ISimComponent _SelectedPart;

        public Window1ViewModel()
        {
            DisplayName = "Window 1";
        }



        public void TestButton()
        {
            RoUtils.PrintMsg("Testing: Uncomment the code that you want to test.");

            //  // Example 1: Rebuild path:
            // IStatement[] selStmts = IoC.Get<ISelectionManager>().GetSelection<IStatement>();
            // if (selStmts.Length > 0 && selStmts[0] is IPathStatement pathStmt)
            // {
            //     RoPath.RebuildPath(pathStmt);
            // }
            //
            // // Example 2: Activate solver preset
            // IRobot robot = RoUtils.GetActiveRobot();
            // bool fine = RoPath.ActivateSolverPreset(robot, PathKind.Via, "pres1");
            // RoUtils.PrintMsg("success: " + fine);
            //
            // // Example 3: Solve weld path
            // //IStatement[] selStmts = IoC.Get<ISelectionManager>().GetSelection<IStatement>();
            // //if (selStmts.Length == 1 && selStmts[0] is IPathStatement pathStmt)
            // //{
            // //    string pathKindStr = (string)pathStmt.GetProperty("PathKind").Value;
            // //    if (pathKindStr == "Weld")
            // //    {
            // //        RoPath.SolvePaths(RoUtils.GetActiveRobot(), PathKind.Process, StmtScope.Selected);
            // //    }
            // //}
        }


        public void ListComponentsAndRobots()
        {
            // 1. Find the Table
            ISimComponent table = null;
            foreach (ISimComponent comp in RoUtils.Application.World.Components)
            {
                if (comp.Name.Trim().Equals("Table de Scan", StringComparison.OrdinalIgnoreCase))
                {
                    table = comp;
                    comp.GetProperty("Category").Value = "";
                    break;
                }
            }

            if (table == null)
            {
                RoUtils.PrintMsg("Error: 'Table' not found.");
                return;
            }

            // 2. Get ONLY components attached to the Table
            HashSet<ISimComponent> attachedParts = new HashSet<ISimComponent>();
            FindAttachedComponents(table.RootNode, table, attachedParts);

            // 3. Open and Read XML
            OpenFileDialog openFileDialog = new OpenFileDialog();
            openFileDialog.Filter = "XML Files (*.xml)|*.xml";
            if (openFileDialog.ShowDialog() != true) return;

            try
            {
                XDocument doc = XDocument.Load(openFileDialog.FileName);
                int updateCount = 0;

                foreach (XElement pose in doc.Descendants("Pose"))
                {
                    string id = pose.Attribute("id")?.Value;
                    if (string.IsNullOrEmpty(id)) continue;

                    // 4. Match XML ID to one of the Attached Components
                    ISimComponent targetPart = null;
                    foreach (ISimComponent part in attachedParts)
                    {
                        // We use Trim() to handle spaces like "_Patin001 #2" vs "_Patin001 #2 "
                        if (part.Name.Trim().Equals(id.Trim(), StringComparison.OrdinalIgnoreCase))
                        {
                            targetPart = part;
                            break;
                        }
                    }

                    if (targetPart != null)
                    {
                        // 5. Parse Coordinates (Invariant Culture for dots vs commas)
                        var posEl = pose.Element("Position");
                        var rotEl = pose.Element("Orientation");

                        double x = double.Parse(posEl.Attribute("x").Value, CultureInfo.InvariantCulture);
                        double y = double.Parse(posEl.Attribute("y").Value, CultureInfo.InvariantCulture);
                        double z = double.Parse(posEl.Attribute("z").Value, CultureInfo.InvariantCulture);

                        double rx = double.Parse(rotEl.Attribute("rx").Value, CultureInfo.InvariantCulture);
                        double ry = double.Parse(rotEl.Attribute("ry").Value, CultureInfo.InvariantCulture);
                        double rz = double.Parse(rotEl.Attribute("rz").Value, CultureInfo.InvariantCulture);

                        // 6. Apply Transformation
                        // We assume XML data is in World Coordinates. 
                        Matrix newPos = new Matrix();
                        newPos.Px = x;
                        newPos.Py = y;
                        newPos.Pz = z;

                        newPos.SetWPR(new Vector3(rx, ry, rz));
                        targetPart.TransformationInReference = newPos;
                        updateCount++;
                        RoUtils.PrintMsg($"Moved Attached Part: '{targetPart.Name}'");
                    }
                }

                // Refresh 3D View
                IoC.Get<IRenderService>().RequestRender();
                RoUtils.PrintMsg($"Done. Updated {updateCount} components on the Table.");
            }
            catch (Exception ex)
            {
                RoUtils.PrintMsg("Error: " + ex.Message);
            }
        }


        // Helper function for Find component on Table.
        private void FindAttachedComponents(ISimNode node, ISimComponent parentOwner, HashSet<ISimComponent> results)
        {
            if (node == null || node.Children == null) return;

            foreach (ISimNode child in node.Children)
            {
                if (child.Component != null && child.Component != parentOwner)
                {
                    results.Add(child.Component);
                }
                else
                {
                    FindAttachedComponents(child, parentOwner, results);
                }
            }
        }



        // Export Data 
        public void ExportPOSEofPiecesToXML()
        {
            // 1. Find the Table
            ISimComponent table = null;
            foreach (ISimComponent comp in RoUtils.Application.World.Components)
            {
                if (comp.Name.Trim().Equals("Table de scan", StringComparison.OrdinalIgnoreCase))
                {
                    table = comp;
                    break;
                }
            }

            if (table == null)
            {
                RoUtils.PrintMsg("Error: 'Table de scan' not found.");
                return;
            }

            // 2. Find Attached Components
            HashSet<ISimComponent> attachedParts = new HashSet<ISimComponent>();
            FindAttachedComponents(table.RootNode, table, attachedParts);

            if (attachedParts.Count == 0)
            {
                RoUtils.PrintMsg("No parts are currently attached to the table.");
                return;
            }

            // 3. Create XML
            XElement root = new XElement("Perception");

            foreach (ISimComponent part in attachedParts)
            {
                // DIRECT SOLUTION: Use the local transformation relative to the parent (Table)
                Matrix localMatrix = part.TransformationInReference;

                // --- POSITION (Relative to Table) ---
                double x = localMatrix.Px;
                double y = localMatrix.Py;
                double z = localMatrix.Pz;

                // --- ORIENTATION (Relative to Table) ---
                // GetEuler() returns angles in degrees
                Vector3 euler = localMatrix.GetEuler();
                Vector3 wpr = localMatrix.GetWPR();

                XElement pose = new XElement("Pose",
                    new XAttribute("id", part.Name),
                    new XElement("Position",
                        new XAttribute("x", x.ToString("F5", CultureInfo.InvariantCulture)),
                        new XAttribute("y", y.ToString("F5", CultureInfo.InvariantCulture)),
                        new XAttribute("z", z.ToString("F5", CultureInfo.InvariantCulture))
                    ),
                    new XElement("Orientation",
                        // FIX: Swap X and Z to match XML labels rx/rz
                        new XAttribute("rx",
                            wpr.X.ToString("F5", CultureInfo.InvariantCulture)), // Put Euler.Z (Roll) into rx
                        new XAttribute("ry", wpr.Y.ToString("F5", CultureInfo.InvariantCulture)), // Pitch stays in ry
                        new XAttribute("rz",
                            wpr.Z.ToString("F5", CultureInfo.InvariantCulture)) // Put Euler.X (Yaw) into rz
                    )
                );

                root.Add(pose);
            }

            // 4. Save
            SaveFileDialog saveDialog = new SaveFileDialog();
            saveDialog.Filter = "XML Files (*.xml)|*.xml";
            saveDialog.FileName = "ExportedPositions_Local.xml";

            if (saveDialog.ShowDialog() == true)
            {
                XDocument doc = new XDocument(new XDeclaration("1.0", "utf-8", "yes"), root);
                doc.Save(saveDialog.FileName);
                RoUtils.PrintMsg($"Saved local positions for {attachedParts.Count} parts.");
            }
        }



        // Creating Routines

        public void CreateRoutinesForEachPiecesOnTables()
        {
            // --- 1. CONFIGURATION ---
            string targetRobotName = "IRB 6700 200/2.60";
            string tableName = "Table de scan";

            IApplication app = IoC.Get<IApplication>();
            IMessageService msg = IoC.Get<IMessageService>();

            // --- 2. FIND THE ROBOT EXECUTOR ---
            ISimComponent robotComp = app.World.Components.FirstOrDefault(c => c.Name == targetRobotName);
            if (robotComp == null)
            {
                msg.AppendMessage($"Error: Robot '{targetRobotName}' not found.", MessageLevel.Error);
                return;
            }

            IRobotExecutor executor = robotComp.Behaviors
                    .FirstOrDefault(b => b.Type == BehaviorType.RobotExecutor)
                as IRobotExecutor;

            IRobotController robCont = robotComp.Behaviors.FirstOrDefault(b => b.Type == BehaviorType.RobotController)
                as IRobotController;

            if (executor == null)
            {
                msg.AppendMessage($"Error: '{targetRobotName}' has no Executor.", MessageLevel.Error);
                return;
            }

            // --- 3. FIND THE TABLE ---
            ISimComponent table = app.World.Components.FirstOrDefault(c =>
                c.Name.Trim().Equals(tableName, StringComparison.OrdinalIgnoreCase));

            if (table == null)
            {
                msg.AppendMessage($"Error: Table '{tableName}' not found.", MessageLevel.Error);
                return;
            }

            // --- 4. GET ATTACHED PARTS ---
            // Reuse your existing helper method
            HashSet<ISimComponent> attachedParts = new HashSet<ISimComponent>();
            FindAttachedComponents(table.RootNode, table, attachedParts);

            if (attachedParts.Count == 0)
            {
                msg.AppendMessage("No parts found on the table.", MessageLevel.Warning);
                return;
            }

            // --- 5. CREATE ROUTINES LOOP ---
            IProgram program = executor.Program;
            int createdCount = 0;

            // foreach (ISimComponent part in attachedParts)
            // {
            //     // Define a naming convention, e.g., "Pick_PartName"
            //     string routineName = $"Pick_{part.Name}";
            //
            //     // Check if routine already exists to avoid duplicates
            //     if (!program.Routines.Any(r => r.Name == routineName))
            //     {
            //         program.AddRoutine(routineName);
            //         IJointMotionStatement ptpStmt = executor.Program.MainRoutine.AddStatement<IJointMotionStatement>();
            //         int ram = program.Routines.Count();
            //         createdCount++;
            //         // Optional: Print to output window
            //         RoUtils.PrintMsg($"Created routine: {routineName}");
            //     }
            //     else
            //     {
            //         RoUtils.PrintMsg($"Skipped: {routineName} already exists.");
            //     }
            // }


            foreach (ISimComponent part in attachedParts)
            {
                string routineName = $"Pick_{part.Name}";

                // 1. DELETE OLD ROUTINE IF IT EXISTS
                IRoutine existingRoutine = program.Routines.FirstOrDefault(r => r.Name == routineName);
                if (existingRoutine != null)
                {
                    program.RemoveRoutine(existingRoutine);
                    RoUtils.PrintMsg($"Deleted old routine: {routineName}");
                }

                // 2. CREATE NEW ROUTINE
                IRoutine newRoutine = program.AddRoutine(routineName);

                // 3. ADD STATEMENTS
                // Note: We use the 'newRoutine' variable, not MainRoutine
                IJointMotionStatement ptpStmt2 = newRoutine.AddStatement<IJointMotionStatement>();
                IJointMotionStatement ptpStmt1 = newRoutine.AddStatement<IJointMotionStatement>();
                ISetDigitalOutputStatement binStmt = newRoutine.AddStatement<ISetDigitalOutputStatement>();
                ILinearMotionStatement linStmt = newRoutine.AddStatement<ILinearMotionStatement>();
                // Find Frame
                ISimComponent part2 = part;
                ISimNode partRootNode = part.RootNode;
                IFrameFeature frameFeature = partRootNode.Features.OfType<IFrameFeature>().FirstOrDefault();


                if (frameFeature != null)
                {
                    List<double> extValues = new List<double>();
                    double calculatedValue = part.TransformationInWorld.Px - 500.0;

                    // Use ternary: if calculation > 0, use it; otherwise, use 0
                    double ext_rail = calculatedValue > 0 ? calculatedValue : 0.0;

                    extValues.Add(ext_rail);
                    // --- PICK STATEMENT ---
                    ptpStmt1.JointSpeed = 0.7;
                    ptpStmt1.Tool = robCont.Tools[0];
                    ptpStmt1.Base = robCont.Bases[0];

                    // Get the base matrix
                    Matrix pickMatrix = part.RootNode.GetFeatureTransformationInWorld(frameFeature);
                    ptpStmt1.Positions[0].TransformationInWorld = pickMatrix;
                    ptpStmt1.Name = "Pick";
                    ptpStmt1.Positions[0].SetExternalJoints(extValues);

                    // --- APPROACH STATEMENT ---
                    ptpStmt2.JointSpeed = 0.7;
                    ptpStmt2.Tool = robCont.Tools[0];
                    ptpStmt2.Base = robCont.Bases[0];

                    // Create a COPY of the pick matrix to modify
                    Matrix approachMatrix = pickMatrix;

                    // Add 100mm to the Z value of THIS specific matrix variable
                    approachMatrix.Pz += 200.0;

                    // Assign the modified matrix to the approach statement
                    ptpStmt2.Positions[0].TransformationInWorld = approachMatrix;
                    ptpStmt2.Name = "Approach";
                    ptpStmt2.Positions[0].SetExternalJoints(extValues);


                    linStmt.Base = robCont.Bases[0];
                    linStmt.Tool = robCont.Tools[0];


                    linStmt.Positions[0].TransformationInWorld = approachMatrix;
                    linStmt.Positions[0].SetExternalJoints(extValues);
                    binStmt.OutputPort = 1;
                    binStmt.OutputValue = true;


                }



                createdCount++;
                RoUtils.PrintMsg($"Created new routine: {routineName}");
            }

            msg.AppendMessage($"Success: Created {createdCount} new routines for {attachedParts.Count} parts.",
                MessageLevel.Info);
        }



        // sub Function
        // Import joint values

        public void ImportJointValues()
        {
            // --- 1. CONFIGURATION ---
            string targetRobotName = "IRB 6700 200/2.60";


            IApplication app = IoC.Get<IApplication>();
            IMessageService msg = IoC.Get<IMessageService>();

            // --- 2. FIND THE ROBOT EXECUTOR ---
            ISimComponent robotComp = app.World.Components.FirstOrDefault(c => c.Name == targetRobotName);
            if (robotComp == null)
            {
                msg.AppendMessage($"Error: Robot '{targetRobotName}' not found.", MessageLevel.Error);
                return;
            }

            IRobotExecutor executor = robotComp.Behaviors
                    .FirstOrDefault(b => b.Type == BehaviorType.RobotExecutor)
                as IRobotExecutor;

            IRobotController robCont = robotComp.Behaviors.FirstOrDefault(b => b.Type == BehaviorType.RobotController)
                as IRobotController;

            if (executor == null)
            {
                msg.AppendMessage($"Error: '{targetRobotName}' has no Executor.", MessageLevel.Error);
                return;
            }

            // 2. CREATE NEW ROUTINE
            IProgram program = executor.Program;
            IRoutine routine = program.AddRoutine("JointRoutine");
            IJointMotionStatement ptpStmt1 = routine.AddStatement<IJointMotionStatement>();

            double[] targetJoints = new double[] { 12, -1.57, 1.57, 10, 10, 20, 1000 };

            var motion_target = robCont.CreateTarget();


            // 1. Define your joint values (degrees/mm as required)
            double[] joint_config = new double[] { 0, -90, 90, 0, 0, 0, 1500.0 };

            // 2. Get the first position frame from your statement
            IPositionFrame pf = ptpStmt1.Positions[0];

            // 3. Apply the forum logic
            pf.SetJoints(targetJoints);

            // Use the robot controller to solve the kinematics
            var mt = robCont.CreateTarget();
            mt.BaseName = ptpStmt1.Base?.Name ?? "";
            mt.ToolName = ptpStmt1.Tool?.Name ?? "";
            mt.CurrentConfiguration = pf.Configuration;

            // This calculates the correct Matrix 'value' from the joints
            mt.SetAllJointValues(targetJoints);

            // Assign the calculated matrix so the robot actually moves to the right spot
            pf.TransformationInReference = mt.TargetMatrix;

        }


        // csv
        public void CreateTrajectoryFromCSV()
        {
            // --- 1. SETUP & FIND ROBOT ---
            string targetRobotName = "IRB 6700 200/2.60";
            string routineName = "CSV_Imported_Path";

            // HARDCODED PATH
            string csvFilePath =
                @"C:\Users\admin\Documents\Amatsumara\Cartesian Naval VC Station\NG station with Schunk Grippers\mtc_merged_traj.csv";

            IApplication app = IoC.Get<IApplication>();
            IMessageService msg = IoC.Get<IMessageService>();

            // Check if file exists
            if (!File.Exists(csvFilePath))
            {
                msg.AppendMessage($"Error: File not found at {csvFilePath}", MessageLevel.Error);
                return;
            }

            // Find Component
            ISimComponent robotComp = app.World.Components.FirstOrDefault(c => c.Name == targetRobotName);
            if (robotComp == null)
            {
                msg.AppendMessage($"Error: Robot '{targetRobotName}' not found.", MessageLevel.Error);
                return;
            }

            // Find Executor and Controller
            IRobotExecutor executor =
                robotComp.Behaviors.FirstOrDefault(b => b.Type == BehaviorType.RobotExecutor) as IRobotExecutor;
            IRobotController robCont =
                robotComp.Behaviors.FirstOrDefault(b => b.Type == BehaviorType.RobotController) as IRobotController;

            if (executor == null || robCont == null)
            {
                msg.AppendMessage("Error: Missing Executor or Controller.", MessageLevel.Error);
                return;
            }

            // --- 2. PREPARE ROUTINE ---
            IProgram program = executor.Program;

            // Clean up old routine if it exists
            IRoutine existing = program.Routines.FirstOrDefault(r => r.Name == routineName);
            if (existing != null) program.RemoveRoutine(existing);

            IRoutine newRoutine = program.AddRoutine(routineName);

            try
            {
                string[] lines = File.ReadAllLines(csvFilePath);
                int pointsCreated = 0;

                // Start loop at i=1 to skip the Header line
                for (int i = 1; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (string.IsNullOrWhiteSpace(line)) continue;

                    string[] parts = line.Split(',');
                    // Expected columns: t, rail, j1, j2, j3, j4, j5, j6 (8 columns)
                    if (parts.Length < 8) continue;

                    // --- 3. PARSE & CONVERT DATA ---

                    // Col 1: Rail (Meters -> mm)
                    double railMM = double.Parse(parts[1]) * 1000.0;

                    // Col 2-7: Robot Joints (Radians -> Degrees)
                    double j1 = double.Parse(parts[2]) * (180.0 / Math.PI);
                    double j2 = double.Parse(parts[3]) * (180.0 / Math.PI);
                    double j3 = double.Parse(parts[4]) * (180.0 / Math.PI);
                    double j4 = double.Parse(parts[5]) * (180.0 / Math.PI);
                    double j5 = double.Parse(parts[6]) * (180.0 / Math.PI);
                    double j6 = double.Parse(parts[7]) * (180.0 / Math.PI);

                    // Create the joint array: [J1, J2, J3, J4, J5, J6, Rail]
                    double[] allJoints = new double[] { j1, j2, j3, j4, j5, j6, railMM };

                    // --- 4. CREATE STATEMENT ---
                    IJointMotionStatement ptpStmt = newRoutine.AddStatement<IJointMotionStatement>();
                    IPositionFrame pf = ptpStmt.Positions[0];

                    // A. Store Joint Data (for the UI / PTP logic)
                    pf.SetJoints(allJoints);

                    // B. Solve Forward Kinematics (The "Master Data" Fix)
                    var motionTarget = robCont.CreateTarget();

                    motionTarget.BaseName = ptpStmt.Base?.Name ?? "";
                    motionTarget.ToolName = ptpStmt.Tool?.Name ?? "";
                    motionTarget.CurrentConfiguration = pf.Configuration;

                    // Force the controller to calculate the 3D Matrix
                    motionTarget.SetAllJointValues(allJoints);

                    // C. Assign the calculated Matrix back to the statement
                    pf.TransformationInReference = motionTarget.TargetMatrix;

                    pointsCreated++;
                }

                msg.AppendMessage($"Success: Imported {pointsCreated} points from hardcoded CSV.", MessageLevel.Info);
            }
            catch (Exception ex)
            {
                msg.AppendMessage($"CSV Error: {ex.Message}", MessageLevel.Error);
            }
        }

        public void TestNew()
        {
            RoUtils.PrintMsg("Testing creating a new button");

            IApplication app = IoC.Get<IApplication>();
            IMessageService msg = IoC.Get<IMessageService>();

            // --- 1. CONFIGURATION ---
            string targetRobotName = "IRB 6700 200/2.60"; // Update if your robot name is different
            string assemblyName = "1P1_1_ass_ronaldo_v2";

            // --- 2. FIND ROBOT & CONTROLLER ---
            ISimComponent robotComp = app.World.Components.FirstOrDefault(c => c.Name == targetRobotName);
            if (robotComp == null)
            {
                msg.AppendMessage($"Error: Robot '{targetRobotName}' not found.", MessageLevel.Error);
                return;
            }

            IRobotExecutor executor =
                robotComp.Behaviors.FirstOrDefault(b => b.Type == BehaviorType.RobotExecutor) as IRobotExecutor;
            IRobotController robCont =
                robotComp.Behaviors.FirstOrDefault(b => b.Type == BehaviorType.RobotController) as IRobotController;
            if (executor == null || robCont == null)
            {
                msg.AppendMessage("Error: Missing Executor or Controller.", MessageLevel.Error);
                return;
            }

            IProgram program = executor.Program;

            // --- 3. FIND THE ASSEMBLY ---
            ISimComponent beam =
                app.World.Components.FirstOrDefault(c =>
                    c.Name.Equals(assemblyName, StringComparison.OrdinalIgnoreCase));
            if (beam == null)
            {
                msg.AppendMessage($"Error: '{assemblyName}' not found.", MessageLevel.Error);
                return;
            }

            ISimNode root = beam.RootNode;

            // --- 4. GATHER ALL NESTED FRAMES ---
            List<IFrameFeature> targetFrames = new List<IFrameFeature>();

            // Loop through top-level geometry (P2, P03, P04, etc.)
            // foreach (IFeature topFeat in root.Features)
            // you check its children then
            // Loop through top-level geometry (P2, P03, P04, etc.)

            foreach (IFeature topFeat in root.Features)
            {
                // 1. THIS IS THE FIX: Cast it to IGeometryFeature first!
                if (topFeat is IGeometryFeature geoFeat)
                {
                    // 2. Now use geoFeat instead of topFeat. The red error will disappear.
                    foreach (IFeature childFeat in geoFeat.Children)
                    {
                        if (childFeat is IFrameFeature frame)
                        {
                            targetFrames.Add(frame);
                        }
                    }
                }
            }

            if (targetFrames.Count == 0)
            {
                msg.AppendMessage("No nested frames found in the assembly.", MessageLevel.Warning);
                return;
            }

            // --- 5. CREATE ROUTINES & PTP STATEMENTS ---
            int routinesCreated = 0;

            foreach (IFrameFeature frame in targetFrames)
            {
                string routineName = $"PlaceAt_{frame.Name}"; // e.g., "GoTo_Frame_02"

                // Clean up old routine if you run this multiple times
                IRoutine existing = program.Routines.FirstOrDefault(r => r.Name == routineName);
                if (existing != null) program.RemoveRoutine(existing);

                // Create new routine
                IRoutine newRoutine = program.AddRoutine(routineName);

                // Add PTP Statement
                IJointMotionStatement ptpStmt1 = newRoutine.AddStatement<IJointMotionStatement>();
                IJointMotionStatement ptpStmt2 = newRoutine.AddStatement<IJointMotionStatement>();
                IJointMotionStatement ptpStmt3 = newRoutine.AddStatement<IJointMotionStatement>();
                IJointMotionStatement ptpStmt4 = newRoutine.AddStatement<IJointMotionStatement>();
                ptpStmt1.Name = $"PTP to {frame.Name}";

                // Optional: Assign default Base and Tool
                ptpStmt1.Base = robCont.Bases.FirstOrDefault();
                ptpStmt1.Tool = robCont.Tools[2];

                // Get the absolute 3D world position of your nested frame
                Matrix worldPosition = root.GetFeatureTransformationInWorld(frame);

                // Assign this position to the statement
                ptpStmt1.Positions[0].TransformationInWorld = worldPosition;

                routinesCreated++;
            }

            // Refresh the UI
            // app.Render = true;
            msg.AppendMessage($"Success: Created {routinesCreated} routines for the manual frames.", MessageLevel.Info);
        }
    }
}

