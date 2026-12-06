using Core.Interfaces;
using Core.Utils;

namespace Core.Model
{
    public sealed record OpenResult(IDisplayResource? FirstOpened, int OpenedCount, int SkippedCount, int FailedCount);

    /// <summary>The list of opened resources shown in the side panel, and which one is selected.</summary>
    public sealed class ResourcePool
    {
        private readonly List<IDisplayResource> _items = new();
        private readonly Func<OpenTarget, IDisplayResource> _factory;

        public ResourcePool() : this(CreateResource)
        {
        }

        public ResourcePool(Func<OpenTarget, IDisplayResource> factory)
        {
            _factory = factory;
        }

        public IReadOnlyList<IDisplayResource> Items => _items;
        public int Count => _items.Count;
        public int Index { get; private set; } = -1;
        public bool HasResource => _items.Count > 0;
        public IDisplayResource? Current => Index >= 0 && Index < _items.Count ? _items[Index] : null;

        /// <summary>
        /// Opens dropped or selected files and folders. Never throws for bad input; returns what happened.
        /// Re-opening something already in the pool selects it (and jumps to the dropped file) instead of duplicating it.
        /// </summary>
        public OpenResult Open(IEnumerable<string?>? paths)
        {
            var scan = FolderScanner.Resolve(paths);
            IDisplayResource? first = null;
            int opened = 0, failed = 0, skipped = scan.SkippedCount;

            foreach (var target in scan.Targets)
            {
                IDisplayResource resource;
                try
                {
                    resource = _factory(target);
                }
                catch (Exception)
                {
                    failed++;
                    continue;
                }

                if (resource.Pages.Count == 0)
                {
                    skipped++;
                    continue;
                }

                var added = Add(resource);
                if (!ReferenceEquals(added, resource) && target.StartFile is not null)
                    added.TryGoTo(target.StartFile);

                first ??= added;
                opened++;
            }

            if (first is not null)
                Select(first);

            return new OpenResult(first, opened, skipped, failed);
        }

        /// <summary>Adds a resource, or selects the existing one with the same source. Returns the resource now selected.</summary>
        public IDisplayResource Add(IDisplayResource resource)
        {
            var existing = Find(resource.SourcePath);
            if (existing is not null)
            {
                Select(existing);
                return existing;
            }

            _items.Add(resource);
            Index = _items.Count - 1;
            return resource;
        }

        public IDisplayResource? Find(string sourcePath) =>
            _items.FirstOrDefault(r => PathHelper.PathsEqual(r.SourcePath, sourcePath));

        public bool Select(IDisplayResource resource)
        {
            var index = _items.IndexOf(resource);
            if (index < 0)
                return false;

            Index = index;
            return true;
        }

        public void Next()
        {
            if (!HasResource) return;
            Index = Index + 1 < _items.Count ? Index + 1 : 0;
        }

        public void Prev()
        {
            if (!HasResource) return;
            Index = Index > 0 ? Index - 1 : _items.Count - 1;
        }

        /// <summary>Closes the selected resource and selects the one before it.</summary>
        public IDisplayResource? RemoveCurrent()
        {
            var current = Current;
            if (current is null)
                return null;

            _items.RemoveAt(Index);
            Index = _items.Count == 0 ? -1 : Math.Max(0, Index - 1);
            return current;
        }

        private static IDisplayResource CreateResource(OpenTarget target) => target.Kind switch
        {
            OpenTargetKind.Pdf => new PdfResource(target.Path),
            _ => new ImageResource(target.Path, target.StartFile)
        };
    }
}
