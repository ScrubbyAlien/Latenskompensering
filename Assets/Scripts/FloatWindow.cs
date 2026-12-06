using System.Linq;
using UnityEngine;

public class FloatWindow
{
    private float[] array;
    private int currentIndex;

    public FloatWindow(int size) {
        array = new float[size];
        currentIndex = 0;
    }

    public void Push(float newValue) {
        array[currentIndex] = newValue;
        currentIndex++;
        currentIndex %= array.Length;
    }

    public float Average() {
        return array.Sum() / array.Length;
    }
}