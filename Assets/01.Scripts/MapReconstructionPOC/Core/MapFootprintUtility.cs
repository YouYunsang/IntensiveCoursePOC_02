using System.Collections.Generic;
using UnityEngine;

namespace MapReconstruction.Poc
{
    /// <summary>
    /// 비정형 Footprint의 90도 회전과 점유 좌표 계산을 담당합니다.
    /// </summary>
    public static class MapFootprintUtility
    {
        /// <summary>
        /// 회전 횟수를 0~3 범위로 정규화합니다.
        /// </summary>
        public static int NormalizeRotation(int rotationQuarterTurns)
        {
            rotationQuarterTurns %= 4;

            if (rotationQuarterTurns < 0)
                rotationQuarterTurns += 4;

            return rotationQuarterTurns;
        }

        /// <summary>
        /// 로컬 Footprint 셀 하나를 시계 방향 90도 단위로 회전합니다.
        /// </summary>
        public static Vector2Int RotateCell(Vector2Int cell, int rotationQuarterTurns)
        {
            int rotation = NormalizeRotation(rotationQuarterTurns);

            switch (rotation)
            {
                case 1:
                    return new Vector2Int(cell.y, -cell.x);
                case 2:
                    return new Vector2Int(-cell.x, -cell.y);
                case 3:
                    return new Vector2Int(-cell.y, cell.x);
                default:
                    return cell;
            }
        }

        /// <summary>
        /// 정의의 Footprint를 회전한 뒤 월드 Grid 좌표 목록으로 변환합니다.
        /// </summary>
        public static void GetOccupiedCoordinates(
            MapPlaceableDefinitionSO definition,
            Vector2Int anchorCoordinate,
            int rotationQuarterTurns,
            List<Vector2Int> results)
        {
            results.Clear();

            if (definition == null)
                return;

            IReadOnlyList<Vector2Int> occupiedCells = definition.OccupiedCells;

            for (int i = 0; i < occupiedCells.Count; i++)
                results.Add(anchorCoordinate + RotateCell(occupiedCells[i], rotationQuarterTurns));
        }

        /// <summary>
        /// 회전값을 고정 방위 enum으로 변환합니다.
        /// </summary>
        public static GridDirection RotationToDirection(int rotationQuarterTurns)
        {
            return (GridDirection)NormalizeRotation(rotationQuarterTurns);
        }

        /// <summary>
        /// 고정 방위를 Grid 좌표상의 단위 벡터로 변환합니다.
        /// </summary>
        public static Vector2Int DirectionToVector(GridDirection direction)
        {
            switch (direction)
            {
                case GridDirection.East:
                    return Vector2Int.right;
                case GridDirection.South:
                    return Vector2Int.down;
                case GridDirection.West:
                    return Vector2Int.left;
                default:
                    return Vector2Int.up;
            }
        }
    }
}
