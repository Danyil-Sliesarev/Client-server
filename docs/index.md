# Індекс доступності

Запит шукає перетини за ResourceId та StartsAt і впорядковує за StartsAt.
Звичайний індекс ResourceId відсікає інші ресурси. Складений індекс також дає діапазон StartsAt і прибирає окреме сортування.

Відтворення: py tests/index_plan.py (100 000 синтетичних записів, медіана 9 серій по 40 запитів).

Результат локального запуску в мікросекундах:

Same result: [(144000, 144045), (144060, 144105)]
Before: [(4, 0, 61, 'SEARCH Reservations USING INDEX IX_Reservations_ResourceId (ResourceId=?)'), (22, 0, 0, 'USE TEMP B-TREE FOR ORDER BY')] | 348.80 µs
After:  [(4, 0, 50, 'SEARCH Reservations USING INDEX IX_Reservations_ResourceId_StartsAt (ResourceId=? AND StartsAt<?)')] | 159.01 µs
Median ratio: 2.19x
