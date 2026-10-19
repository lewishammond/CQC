using Unity.GraphToolkit.Editor;

namespace CQC.Game.AI.Editor
{
    /// <summary>Right-click → Add Input / Add Action, listing every input and action by category.</summary>
    internal static class BotGraphMenus
    {
        [GraphMenu(typeof(BotBrainGraph))]
        private static void AddBrainEntries(GraphMenuContext context)
        {
            AddInputs(context);
            foreach (var info in BotTypeLibrary.Actions) {
                var picked = info;
                context.AppendAction($"Add Action/{picked.MenuPath}", () => {
                    var node = new ActionNode();
                    context.Graph.UndoBeginRecordGraph($"Add {picked.Title}");
                    context.Graph.AddNode(node);
                    node.Position = context.MousePosition;
                    node.SetType(picked.Id);
                    node.CreateBlockNode<ConsiderationNode>(0);
                    context.Graph.UndoEndRecordGraph();
                });
            }
        }

        [GraphMenu(typeof(BotBrainPartGraph))]
        private static void AddPartEntries(GraphMenuContext context) => AddInputs(context);

        private static void AddInputs(GraphMenuContext context)
        {
            foreach (var info in BotTypeLibrary.Inputs) {
                var picked = info;
                context.AppendAction($"Add Input/{picked.MenuPath}", () => {
                    var node = new InputNode();
                    context.Graph.UndoBeginRecordGraph($"Add {picked.Title}");
                    context.Graph.AddNode(node);
                    node.Position = context.MousePosition;
                    node.SetType(picked.Id);
                    context.Graph.UndoEndRecordGraph();
                });
            }
        }
    }
}
