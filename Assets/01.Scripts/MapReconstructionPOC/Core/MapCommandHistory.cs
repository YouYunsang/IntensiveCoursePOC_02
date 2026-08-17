using System.Collections.Generic;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 지도 편집 명령의 Undo/Redo Stack을 관리합니다.
    /// </summary>
    public sealed class MapCommandHistory
    {
        private readonly Stack<IMapEditCommand> _undoStack = new Stack<IMapEditCommand>();
        private readonly Stack<IMapEditCommand> _redoStack = new Stack<IMapEditCommand>();

        public bool CanUndo => _undoStack.Count > 0;
        public bool CanRedo => _redoStack.Count > 0;

        /// <summary>
        /// 명령을 실행한 뒤 성공한 명령만 Undo Stack에 기록합니다.
        /// </summary>
        public bool TryExecute(IMapEditCommand command)
        {
            if (command == null || !command.Execute())
                return false;

            _undoStack.Push(command);
            _redoStack.Clear();
            return true;
        }

        /// <summary>
        /// 가장 최근에 성공한 편집 명령을 되돌립니다.
        /// </summary>
        public bool TryUndo(out MapEditChangeKind changeKind)
        {
            changeKind = MapEditChangeKind.None;

            if (_undoStack.Count == 0)
                return false;

            IMapEditCommand command = _undoStack.Pop();
            command.Undo();
            _redoStack.Push(command);
            changeKind = command.ChangeKind;
            return true;
        }

        /// <summary>
        /// 가장 최근에 Undo한 명령을 다시 실행합니다.
        /// </summary>
        public bool TryRedo(out MapEditChangeKind changeKind)
        {
            changeKind = MapEditChangeKind.None;

            if (_redoStack.Count == 0)
                return false;

            IMapEditCommand command = _redoStack.Pop();

            if (!command.Execute())
            {
                _redoStack.Push(command);
                return false;
            }

            _undoStack.Push(command);
            changeKind = command.ChangeKind;
            return true;
        }

        /// <summary>
        /// Snapshot 불러오기처럼 편집 기준점이 바뀔 때 모든 History를 비웁니다.
        /// </summary>
        public void Clear()
        {
            _undoStack.Clear();
            _redoStack.Clear();
        }
    }
}
