using System;

namespace GimbalDisplay.Core
{
    /// <summary>
    /// Boolean occupancy of the (azimuth x elevation) domain around the hull.
    /// Azimuth is measured from the hull forward axis towards the hull right axis
    /// (-180..180 degrees), elevation is up positive (-90..90 degrees).
    /// </summary>
    public sealed class CoverageMask
    {
        private readonly bool[] _cells;

        public readonly int AzCells;
        public readonly int ElCells;
        public readonly float AzStep;
        public readonly float ElStep;

        public CoverageMask(int azCells, int elCells)
        {
            AzCells = Math.Max(1, azCells);
            ElCells = Math.Max(1, elCells);
            AzStep = 360f / AzCells;
            ElStep = 180f / ElCells;
            _cells = new bool[AzCells * ElCells];
        }

        public bool this[int azIndex, int elIndex]
        {
            get { return _cells[WrapAz(azIndex) * ElCells + ClampEl(elIndex)]; }
            set { _cells[WrapAz(azIndex) * ElCells + ClampEl(elIndex)] = value; }
        }

        public int Count
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _cells.Length; i++)
                {
                    if (_cells[i]) count++;
                }

                return count;
            }
        }

        public float CoverageFraction
        {
            get { return _cells.Length == 0 ? 0f : (float)Count / _cells.Length; }
        }

        /// <summary>Azimuth of the centre of a cell, in degrees.</summary>
        public float AzOfCell(int azIndex)
        {
            return -180f + (WrapAz(azIndex) + 0.5f) * AzStep;
        }

        /// <summary>Elevation of the centre of a cell, in degrees.</summary>
        public float ElOfCell(int elIndex)
        {
            return -90f + (ClampEl(elIndex) + 0.5f) * ElStep;
        }

        /// <summary>Nearest cell for an azimuth/elevation pair.</summary>
        public void CellOf(float azDegrees, float elDegrees, out int azIndex, out int elIndex)
        {
            azIndex = WrapAz((int)Math.Floor((azDegrees + 180f) / AzStep));
            elIndex = ClampEl((int)Math.Floor((elDegrees + 90f) / ElStep));
        }

        public bool Contains(float azDegrees, float elDegrees)
        {
            CellOf(azDegrees, elDegrees, out int azIndex, out int elIndex);
            return this[azIndex, elIndex];
        }

        /// <summary>True when the cell or any 4-neighbour is outside (i.e. it is on the silhouette).</summary>
        public bool IsEdge(int azIndex, int elIndex)
        {
            if (!this[azIndex, elIndex]) return false;
            return !this[azIndex - 1, elIndex] || !this[azIndex + 1, elIndex]
                   || !this[azIndex, elIndex - 1] || !this[azIndex, elIndex + 1];
        }

        public bool HasAny
        {
            get
            {
                for (int i = 0; i < _cells.Length; i++)
                {
                    if (_cells[i]) return true;
                }

                return false;
            }
        }

        /// <summary>
        /// Elevation extremes of the covered cells and whether every azimuth column has
        /// at least one covered cell.
        /// </summary>
        public bool TryGetEnvelopeExtremes(out float minimumElevation, out float maximumElevation, out bool fullAzimuth)
        {
            minimumElevation = 0f;
            maximumElevation = 0f;
            fullAzimuth = false;

            bool initialized = false;
            bool everyAzimuth = true;
            for (int a = 0; a < AzCells; a++)
            {
                bool columnHasCoverage = false;
                for (int e = 0; e < ElCells; e++)
                {
                    if (!_cells[a * ElCells + e]) continue;

                    columnHasCoverage = true;
                    float elevation = ElOfCell(e);
                    if (!initialized)
                    {
                        minimumElevation = elevation;
                        maximumElevation = elevation;
                        initialized = true;
                    }
                    else
                    {
                        if (elevation < minimumElevation) minimumElevation = elevation;
                        if (elevation > maximumElevation) maximumElevation = elevation;
                    }
                }

                if (!columnHasCoverage) everyAzimuth = false;
            }

            fullAzimuth = everyAzimuth;
            return initialized;
        }

        /// <summary>True when the azimuth column contains at least one covered cell.</summary>
        public bool ColumnHasCoverage(int azIndex)
        {
            int column = WrapAz(azIndex) * ElCells;
            for (int e = 0; e < ElCells; e++)
            {
                if (_cells[column + e]) return true;
            }

            return false;
        }

        /// <summary>
        /// Width of the covered azimuth range in degrees, measured across the largest gap
        /// (360 when every azimuth is covered, 0 when nothing is covered).
        /// </summary>
        public float AzimuthSpanDegrees()
        {
            int coveredColumns = 0;
            for (int a = 0; a < AzCells; a++)
            {
                if (ColumnHasCoverage(a)) coveredColumns++;
            }

            if (coveredColumns == 0) return 0f;
            if (coveredColumns == AzCells) return 360f;

            int longestGap = 0;
            int currentGap = 0;
            for (int i = 0; i < AzCells * 2; i++)
            {
                if (!ColumnHasCoverage(i % AzCells))
                {
                    currentGap++;
                    if (currentGap > longestGap) longestGap = currentGap;
                }
                else
                {
                    currentGap = 0;
                }
            }

            if (longestGap > AzCells) longestGap = AzCells;
            return Math.Max(0f, 360f - longestGap * AzStep);
        }

        private int WrapAz(int index)
        {
            int wrapped = index % AzCells;
            return wrapped < 0 ? wrapped + AzCells : wrapped;
        }

        private int ClampEl(int index)
        {
            if (index < 0) return 0;
            if (index >= ElCells) return ElCells - 1;
            return index;
        }
    }
}
